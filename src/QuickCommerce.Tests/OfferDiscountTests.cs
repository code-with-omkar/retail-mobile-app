using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using QuickCommerce.Api.Security;
using QuickCommerce.Application;
using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Application.Services;
using QuickCommerce.Application.Validators;
using QuickCommerce.Domain;
using QuickCommerce.Infrastructure;
using QuickCommerce.Infrastructure.Security;
using Xunit;

namespace QuickCommerce.Tests;

/// <summary>P20: an offer can carry a percent off chosen products and a banner picture. The server decides every price.</summary>
public sealed class OfferDiscountTests
{
    private sealed class FixedScope(bool admin, Guid organizationId) : IAuthorizationScopeService
    {
        private AuthorizationScope Scope => new(Guid.NewGuid(), organizationId, new HashSet<string> { admin ? "ApplicationAdmin" : "StoreStaff" }, new HashSet<Guid>(), new HashSet<string>());
        public Task<AuthorizationScope?> ResolveAsync(CancellationToken cancellationToken = default) => Task.FromResult<AuthorizationScope?>(Scope);
        public Task<AuthorizationScope?> ResolveForUserAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<AuthorizationScope?>(Scope);
        public Task<bool> HasPermissionAsync(string permissionCode, CancellationToken cancellationToken = default) => Task.FromResult(admin);
        public Task<bool> CanAccessStoreAsync(Guid storeId, CancellationToken cancellationToken = default) => Task.FromResult(admin);
        public Task<bool> OwnsCustomerAsync(Guid customerId, CancellationToken cancellationToken = default) => Task.FromResult(false);
    }

    private sealed class FixedUser(UserContext? context) : ICurrentUserContextResolver
    {
        public Task<UserContext?> ResolveAsync(CancellationToken cancellationToken = default) => Task.FromResult(context);
    }

    private sealed class MemoryImages : IImageStore
    {
        public Dictionary<string, byte[]> Files { get; } = [];

        public Task<string> SaveAsync(string name, string extension, byte[] content, CancellationToken cancellationToken = default) => SaveAsync("products", name, extension, content, cancellationToken);

        public Task<string> SaveAsync(string folder, string name, string extension, byte[] content, CancellationToken cancellationToken = default)
        {
            var path = $"/media/{folder}/{name}.{extension}";
            Files[path] = content;
            return Task.FromResult(path);
        }

        public Task DeleteAsync(string? publicPath, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class NoCache : ICacheService
    {
        public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default) => Task.FromResult(default(T));
        public Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RemoveAsync(string key, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class Rig
    {
        public required InMemoryCommerceStore Data { get; init; }
        public required TestClock Clock { get; init; }
        public required MemoryImages Images { get; init; }
        public required Store Harbor { get; init; }
        public required Store Other { get; init; }
        public required Product Tomato { get; init; }
        public required ProductVariant Kilo { get; init; }
        public required CampaignAdminService Admin { get; init; }
        public required CampaignAdminService StaffOfHarbor { get; init; }
        public required CampaignAdminService StaffOfOther { get; init; }
        public required CatalogService Catalogue { get; init; }
        public required CartService Cart { get; init; }
        public required CheckoutService Checkout { get; init; }

        public DateTime Now => Clock.Now.UtcDateTime;

        public CampaignRequest Discount(int percent, IReadOnlyList<Guid>? stores = null, bool notify = true, int days = 3, IReadOnlyList<Guid>? products = null) =>
            new("Tomato week", notify ? "Fresh tomatoes for less." : null, StoreIds: stores, DiscountPercent: percent, EndsAt: Now.AddDays(days), ProductIds: products ?? [Tomato.Id], Notify: notify);
    }

    private static Rig Create(decimal kiloPrice = 100)
    {
        var data = InMemoryCommerceStore.CreateSeeded();
        var clock = new TestClock(new DateTimeOffset(2026, 10, 15, 10, 0, 0, TimeSpan.Zero));
        var images = new MemoryImages();
        var harbor = data.Stores.Single(store => store.Name == "Harbor Point Dark Store");
        var other = data.Stores.First(store => store.Id != harbor.Id);
        var tomato = data.Products.Single(product => product.Name == "Tomato");
        var kilo = data.DefaultVariantOf(tomato);
        kilo.Price = kiloPrice;
        kilo.Mrp = null;
        var organization = data.Organizations.Single().Id;
        var user = data.Users.Single();
        CampaignAdminService Staff(Store store) => new(data, new FixedScope(false, organization), new FixedUser(new UserContext(user.Id, organization, store.Id, Role.StoreStaff)), clock, images: images);
        var currentUser = new HttpContextCurrentUser(new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, user.ExternalSubject),
                    new Claim("organization_id", organization.ToString())
                ], "Test"))
            }
        });
        var resolver = new CurrentUserContextResolver(currentUser, data);
        return new Rig
        {
            Data = data,
            Clock = clock,
            Images = images,
            Harbor = harbor,
            Other = other,
            Tomato = tomato,
            Kilo = kilo,
            Admin = new CampaignAdminService(data, new FixedScope(true, organization), new FixedUser(null), clock, images: images),
            StaffOfHarbor = Staff(harbor),
            StaffOfOther = Staff(other),
            Catalogue = new CatalogService(data, new StoreSelectionService(), new NoCache(), new DeliveryEstimator(new DeliverySettings()), null, clock, data),
            Cart = new CartService(data, resolver, new AddCartItemRequestValidator(), new UpdateCartItemRequestValidator(), null, data, clock),
            Checkout = new CheckoutService(data, resolver, new CheckoutRequestValidator(), timeProvider: clock)
        };
    }

    private static byte[] Png() => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];

    private static async Task<CatalogProductResponse> ShownAt(Rig rig, Store store) =>
        (await rig.Catalogue.GetCatalogProductForStoreAsync(rig.Tomato.Id, store.Id)).Product!;

    // ---------------- sale countdown ----------------

    [Fact]
    public async Task A_countdown_needs_an_end_time_and_can_be_switched_on_the_card()
    {
        var rig = Create();

        var message = rig.Discount(10) with { DiscountPercent = 0, EndsAt = null, ProductIds = [], ShowCountdown = true };
        Assert.Equal(CampaignOperationStatus.InvalidRequest, (await rig.Admin.CreateAsync(message)).Status);

        var made = (await rig.Admin.CreateAsync(rig.Discount(10) with { ShowCountdown = true })).Value!;
        Assert.True(made.ShowCountdown);
        Assert.True((await rig.Admin.UpdateCardAsync(made.Id, new CampaignCardRequest(null, null))).Value!.ShowCountdown);
        Assert.False((await rig.Admin.UpdateCardAsync(made.Id, new CampaignCardRequest(null, null, ShowCountdown: false))).Value!.ShowCountdown);
    }

    // ---------------- picture sizes ----------------

    [Fact]
    public async Task An_offer_keeps_its_picture_size_and_an_unknown_one_is_refused()
    {
        var rig = Create();

        Assert.Equal(CampaignOperationStatus.InvalidRequest, (await rig.Admin.CreateAsync(rig.Discount(10) with { PictureShape = "huge" })).Status);
        var made = (await rig.Admin.CreateAsync(rig.Discount(10) with { PictureShape = " Square " })).Value!;
        Assert.Equal("square", made.PictureShape);
        Assert.Equal("square", (await rig.Admin.UpdateCardAsync(made.Id, new CampaignCardRequest(null, null))).Value!.PictureShape);
        Assert.Equal("tall", (await rig.Admin.UpdateCardAsync(made.Id, new CampaignCardRequest(null, null, PictureShape: "tall"))).Value!.PictureShape);
        Assert.Null((await rig.Admin.UpdateCardAsync(made.Id, new CampaignCardRequest(null, null, PictureShape: ""))).Value!.PictureShape);
    }

    // ---------------- banner size and order on Home ----------------

    [Fact]
    public async Task Banners_are_full_or_half_and_Home_lists_them_in_the_order_an_admin_sets()
    {
        var rig = Create();

        Assert.Equal(CampaignOperationStatus.InvalidRequest, (await rig.Admin.CreateAsync(new("Bad", "Body", BannerSize: "tiny"))).Status);
        var firstResult = await rig.Admin.CreateAsync(new("First", "Body", BannerSize: "half")); Assert.True(firstResult.Value is not null, firstResult.Status + ": " + firstResult.Message);
        var first = firstResult.Value!;
        var secondResult = await rig.Admin.CreateAsync(new("Second", "Body", BannerSize: " Half ")); Assert.True(secondResult.Value is not null, secondResult.Status + ": " + secondResult.Message);
        var second = secondResult.Value!;
        var third = (await rig.Admin.CreateAsync(new("Third", "Body"))).Value!;
        Assert.Equal(("half", "half", "full"), (first.BannerSize, second.BannerSize, third.BannerSize));
        Assert.Equal(CampaignOperationStatus.InvalidRequest, (await rig.Admin.UpdateCardAsync(first.Id, new CampaignCardRequest(null, null, BannerSize: "wide"))).Status);

        await rig.Admin.UpdateCardAsync(third.Id, new CampaignCardRequest(null, null, BannerOrder: -1));
        await rig.Admin.UpdateCardAsync(first.Id, new CampaignCardRequest(null, null, BannerOrder: 2));
        await rig.Admin.UpdateCardAsync(second.Id, new CampaignCardRequest(null, null, BannerSize: "full", BannerOrder: 1));

        var shown = await rig.Data.GetActiveOffersAsync(rig.Harbor.Id, rig.Now);

        Assert.Equal(["Third", "Second", "First"], shown.Select(offer => offer.TitleEn));
        Assert.Equal(["full", "full", "half"], shown.Select(offer => offer.BannerSize));
    }

    // ---------------- removing ----------------

    [Fact]
    public async Task A_removed_offer_leaves_the_list_and_stops_its_discount_but_is_kept()
    {
        var rig = Create();
        var offer = (await rig.Admin.CreateAsync(rig.Discount(20))).Value!;
        await rig.Data.PublishDueCampaignsAsync(rig.Now);

        var removed = await rig.Admin.RemoveAsync(offer.Id);

        Assert.Equal(CampaignOperationStatus.Succeeded, removed.Status);
        Assert.Empty((await rig.Admin.ListAsync()).Value!);
        var kept = Assert.Single(rig.Data.Campaigns);
        Assert.False(kept.IsActive);
        Assert.NotNull(kept.RemovedAt);
        Assert.False(OfferRules.IsOpenable(kept, rig.Now));
        Assert.False(OfferRules.DiscountRunning(kept, rig.Now));
        Assert.Equal(CampaignOperationStatus.NotFound, (await rig.Admin.RemoveAsync(offer.Id)).Status);
    }

    // ---------------- the price rule ----------------

    [Theory]
    [InlineData(100, 20, 80)]
    [InlineData(33, 15, 28.05)]
    [InlineData(99.99, 10, 89.99)]
    [InlineData(10, 0, 10)]
    [InlineData(10, 90, 1)]
    public void The_price_after_a_percent_is_rounded_to_the_paisa(double price, int percent, double expected) =>
        Assert.Equal((decimal)expected, OfferPricing.Apply((decimal)price, percent));

    [Fact]
    public void Offers_never_add_up_the_highest_percent_is_used() => Assert.Equal(25, OfferPricing.Best([10, 25, 5]));

    // ---------------- who may make a discount, and what it needs ----------------

    [Fact]
    public async Task An_administrator_creates_a_discount_with_a_message_a_picture_and_products()
    {
        var rig = Create();
        var upload = await rig.Admin.UploadImageAsync(new MemoryStream(Png()), Png().Length);
        Assert.Equal(CampaignOperationStatus.Succeeded, upload.Status);
        Assert.Matches("^/media/offers/[a-z0-9]+\\.png$", upload.Value!);

        var result = await rig.Admin.CreateAsync(rig.Discount(20) with { ImageUrl = upload.Value });

        Assert.Equal(CampaignOperationStatus.Succeeded, result.Status);
        var offer = result.Value!;
        Assert.Equal((20, true, upload.Value), (offer.DiscountPercent, offer.Notify, offer.ImageUrl));
        Assert.Equal(rig.Now.AddDays(3), offer.EndsAt);
        Assert.Equal(["Tomato"], offer.Products!.Select(product => product.Name));
        Assert.True(offer.AllStores);
    }

    [Fact]
    public async Task A_discount_can_run_quietly_with_no_message()
    {
        var rig = Create();

        var result = await rig.Admin.CreateAsync(rig.Discount(10, notify: false));

        Assert.Equal(CampaignOperationStatus.Succeeded, result.Status);
        Assert.False(result.Value!.Notify);
        Assert.Equal(string.Empty, result.Value.BodyEn);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(91)]
    public async Task A_discount_must_be_between_1_and_90_percent(int percent)
    {
        var rig = Create();

        Assert.Equal(CampaignOperationStatus.InvalidRequest, (await rig.Admin.CreateAsync(rig.Discount(percent))).Status);
        Assert.Empty(rig.Data.Campaigns);
    }

    [Fact]
    public async Task A_discount_needs_products_a_later_end_and_no_more_than_90_days()
    {
        var rig = Create();

        Assert.Equal(CampaignOperationStatus.InvalidRequest, (await rig.Admin.CreateAsync(rig.Discount(10, products: []))).Status);
        Assert.Equal(CampaignOperationStatus.InvalidRequest, (await rig.Admin.CreateAsync(rig.Discount(10) with { EndsAt = null })).Status);
        Assert.Equal(CampaignOperationStatus.InvalidRequest, (await rig.Admin.CreateAsync(rig.Discount(10) with { EndsAt = rig.Now })).Status);
        Assert.Equal(CampaignOperationStatus.InvalidRequest, (await rig.Admin.CreateAsync(rig.Discount(10, days: 91))).Status);
        Assert.Equal(CampaignOperationStatus.Succeeded, (await rig.Admin.CreateAsync(rig.Discount(10, days: 90))).Status);
    }

    [Fact]
    public async Task A_made_up_or_switched_off_product_is_refused()
    {
        var rig = Create();
        var off = rig.Data.Products.First(product => product.Id != rig.Tomato.Id);
        off.IsActive = false;

        Assert.Equal(CampaignOperationStatus.InvalidRequest, (await rig.Admin.CreateAsync(rig.Discount(10, products: [Guid.NewGuid()]))).Status);
        Assert.Equal(CampaignOperationStatus.InvalidRequest, (await rig.Admin.CreateAsync(rig.Discount(10, products: [off.Id]))).Status);
    }

    [Fact]
    public async Task A_message_only_offer_still_needs_its_message_and_a_quiet_offer_needs_a_discount()
    {
        var rig = Create();

        Assert.Equal(CampaignOperationStatus.InvalidRequest, (await rig.Admin.CreateAsync(new CampaignRequest("Hello"))).Status);
        Assert.Equal(CampaignOperationStatus.InvalidRequest, (await rig.Admin.CreateAsync(new CampaignRequest("Hello", Notify: false))).Status);
        var message = await rig.Admin.CreateAsync(new CampaignRequest("Hello", "A message."));
        Assert.Equal(CampaignOperationStatus.Succeeded, message.Status);
        Assert.Equal((0, null), (message.Value!.DiscountPercent, message.Value.EndsAt));
    }

    [Theory]
    [InlineData("/media/products/abc.png")]
    [InlineData("https://evil.example/x.png")]
    [InlineData("/media/offers/../../secret.png")]
    [InlineData("/media/offers/abc.svg")]
    public async Task Only_a_picture_this_api_saved_can_be_used(string path)
    {
        var rig = Create();

        var result = await rig.Admin.CreateAsync(rig.Discount(10) with { ImageUrl = path });

        Assert.Equal(CampaignOperationStatus.InvalidRequest, result.Status);
    }

    [Fact]
    public async Task The_picture_is_judged_by_its_content_and_size()
    {
        var rig = Create();

        var text = await rig.Admin.UploadImageAsync(new MemoryStream("<svg onload=alert(1)>"u8.ToArray()), 21);
        var big = new byte[CatalogAdminService.MaxImageBytes + 1];
        Png().CopyTo(big, 0);
        var tooBig = await rig.Admin.UploadImageAsync(new MemoryStream(big), big.Length);
        var empty = await rig.Admin.UploadImageAsync(new MemoryStream([]), 0);

        Assert.All(new[] { text, tooBig, empty }, result => Assert.Equal(CampaignOperationStatus.InvalidRequest, result.Status));
        Assert.Empty(rig.Images.Files);
    }

    [Fact]
    public async Task A_customer_or_unknown_caller_cannot_upload_pictures_or_search_products()
    {
        var rig = Create();
        var stranger = new CampaignAdminService(rig.Data, new FixedScope(false, rig.Data.Organizations.Single().Id), new FixedUser(null), rig.Clock, images: rig.Images);

        Assert.Equal(CampaignOperationStatus.Unauthorized, (await stranger.UploadImageAsync(new MemoryStream(Png()), Png().Length)).Status);
        Assert.Equal(CampaignOperationStatus.Unauthorized, (await stranger.SearchProductsAsync("tom")).Status);
    }

    [Fact]
    public async Task Staff_discount_only_their_own_store_and_cannot_end_another_stores_offer()
    {
        var rig = Create();

        var own = (await rig.StaffOfHarbor.CreateAsync(rig.Discount(20, stores: [rig.Other.Id]))).Status;
        var offer = (await rig.StaffOfHarbor.CreateAsync(rig.Discount(20))).Value!;

        Assert.Equal(CampaignOperationStatus.Unauthorized, own);
        Assert.Equal([rig.Harbor.Id], offer.Stores.Select(store => store.Id));
        Assert.Equal(CampaignOperationStatus.NotFound, (await rig.StaffOfOther.EndDiscountAsync(offer.Id)).Status);
    }

    [Fact]
    public async Task The_product_picker_finds_active_products_by_name()
    {
        var rig = Create();

        var found = (await rig.Admin.SearchProductsAsync("toma")).Value!;
        var none = (await rig.Admin.SearchProductsAsync("no such thing")).Value!;

        Assert.Contains(found, product => product.Id == rig.Tomato.Id);
        Assert.Empty(none);
    }

    // ---------------- when a discount is on ----------------

    [Fact]
    public async Task A_discount_runs_from_its_start_to_its_end_and_never_when_cancelled()
    {
        var rig = Create();
        var offer = (await rig.Admin.CreateAsync(rig.Discount(20) with { StartsAt = rig.Now.AddHours(2) })).Value!;
        var campaign = rig.Data.Campaigns.Single(item => item.Id == offer.Id);

        Assert.False(OfferRules.DiscountRunning(campaign, rig.Now));
        Assert.True(OfferRules.DiscountRunning(campaign, rig.Now.AddHours(3)));
        Assert.False(OfferRules.DiscountRunning(campaign, rig.Now.AddDays(3)));
        await rig.Admin.CancelAsync(offer.Id);
        Assert.False(OfferRules.DiscountRunning(campaign, rig.Now.AddHours(3)));
    }

    [Fact]
    public async Task An_offer_with_an_unpaid_fee_gives_no_discount()
    {
        var rig = Create();
        await rig.Admin.CreateAsync(rig.Discount(20));
        var campaign = rig.Data.Campaigns.Single();

        campaign.PaymentStatus = PaymentState.Created;
        Assert.False(OfferRules.DiscountRunning(campaign, rig.Now));
        campaign.PaymentStatus = PaymentState.Paid;
        Assert.True(OfferRules.DiscountRunning(campaign, rig.Now));
    }

    [Fact]
    public async Task Ending_a_running_discount_stops_it_and_ending_twice_is_a_conflict()
    {
        var rig = Create();
        var offer = (await rig.Admin.CreateAsync(rig.Discount(20))).Value!;
        Assert.Equal(80m, (await ShownAt(rig, rig.Harbor)).Price);

        var ended = await rig.Admin.EndDiscountAsync(offer.Id);

        Assert.Equal(CampaignOperationStatus.Succeeded, ended.Status);
        Assert.Equal(100m, (await ShownAt(rig, rig.Harbor)).Price);
        var again = await rig.Admin.EndDiscountAsync(offer.Id);
        Assert.Equal((CampaignOperationStatus.Conflict, CampaignReasons.DiscountAlreadyEnded), (again.Status, again.Reason));
        Assert.Equal(CampaignOperationStatus.NotFound, (await rig.Admin.EndDiscountAsync(Guid.NewGuid())).Status);
    }

    [Fact]
    public async Task A_message_only_offer_has_no_discount_to_end()
    {
        var rig = Create();
        var offer = (await rig.Admin.CreateAsync(new CampaignRequest("Hello", "A message."))).Value!;

        Assert.Equal(CampaignOperationStatus.Conflict, (await rig.Admin.EndDiscountAsync(offer.Id)).Status);
    }

    // ---------------- changing the schedule ----------------

    [Fact]
    public async Task A_waiting_offer_can_be_moved_and_a_start_in_the_past_means_now()
    {
        var rig = Create();
        var offer = (await rig.Admin.CreateAsync(rig.Discount(20) with { StartsAt = rig.Now.AddHours(2) })).Value!;

        var moved = await rig.Admin.UpdateScheduleAsync(offer.Id, new CampaignScheduleRequest(rig.Now.AddDays(1), rig.Now.AddDays(4)));
        var campaign = rig.Data.Campaigns.Single(item => item.Id == offer.Id);
        Assert.Equal(CampaignOperationStatus.Succeeded, moved.Status);
        Assert.Equal((rig.Now.AddDays(1), rig.Now.AddDays(4)), (campaign.StartsAt, campaign.EndsAt));

        await rig.Admin.UpdateScheduleAsync(offer.Id, new CampaignScheduleRequest(rig.Now.AddDays(-2)));
        Assert.Equal(rig.Now, campaign.StartsAt);
    }

    [Fact]
    public async Task A_schedule_that_does_not_fit_is_refused_and_nothing_changes()
    {
        var rig = Create();
        var offer = (await rig.Admin.CreateAsync(rig.Discount(20) with { StartsAt = rig.Now.AddHours(2) })).Value!;
        var campaign = rig.Data.Campaigns.Single(item => item.Id == offer.Id);
        var (start, end) = (campaign.StartsAt, campaign.EndsAt);

        Assert.Equal(CampaignOperationStatus.InvalidRequest, (await rig.Admin.UpdateScheduleAsync(offer.Id, new CampaignScheduleRequest(rig.Now.AddDays(5), rig.Now.AddDays(4)))).Status);
        Assert.Equal(CampaignOperationStatus.InvalidRequest, (await rig.Admin.UpdateScheduleAsync(offer.Id, new CampaignScheduleRequest(rig.Now.AddHours(3), rig.Now.AddDays(100)))).Status);
        Assert.Equal((start, end), (campaign.StartsAt, campaign.EndsAt));
    }

    [Fact]
    public async Task A_running_discount_can_be_extended_but_its_start_is_fixed_once_sent()
    {
        var rig = Create();
        var offer = (await rig.Admin.CreateAsync(rig.Discount(20))).Value!;
        var campaign = rig.Data.Campaigns.Single(item => item.Id == offer.Id);
        campaign.PublishedAt = rig.Now;

        var later = await rig.Admin.UpdateScheduleAsync(offer.Id, new CampaignScheduleRequest(EndsAt: rig.Now.AddDays(10)));
        var restart = await rig.Admin.UpdateScheduleAsync(offer.Id, new CampaignScheduleRequest(StartsAt: rig.Now.AddDays(1)));

        Assert.Equal(CampaignOperationStatus.Succeeded, later.Status);
        Assert.Equal(rig.Now.AddDays(10), campaign.EndsAt);
        Assert.Equal((CampaignOperationStatus.Conflict, CampaignReasons.AlreadySent), (restart.Status, restart.Reason));
    }

    [Fact]
    public async Task A_cancelled_or_ended_offer_or_another_stores_offer_cannot_be_rescheduled()
    {
        var rig = Create();
        var cancelled = (await rig.Admin.CreateAsync(rig.Discount(20) with { StartsAt = rig.Now.AddHours(2) })).Value!;
        await rig.Admin.CancelAsync(cancelled.Id);
        var ended = (await rig.Admin.CreateAsync(rig.Discount(20))).Value!;
        await rig.Admin.EndDiscountAsync(ended.Id);
        var own = (await rig.StaffOfHarbor.CreateAsync(rig.Discount(20))).Value!;
        var message = (await rig.Admin.CreateAsync(new CampaignRequest("Hello", "A message."))).Value!;

        Assert.Equal(CampaignOperationStatus.Conflict, (await rig.Admin.UpdateScheduleAsync(cancelled.Id, new CampaignScheduleRequest(rig.Now.AddDays(1)))).Status);
        Assert.Equal(CampaignOperationStatus.Conflict, (await rig.Admin.UpdateScheduleAsync(ended.Id, new CampaignScheduleRequest(EndsAt: rig.Now.AddDays(2)))).Status);
        Assert.Equal(CampaignOperationStatus.NotFound, (await rig.StaffOfOther.UpdateScheduleAsync(own.Id, new CampaignScheduleRequest(rig.Now.AddDays(1)))).Status);
        Assert.Equal(CampaignOperationStatus.Succeeded, (await rig.StaffOfHarbor.UpdateScheduleAsync(own.Id, new CampaignScheduleRequest(EndsAt: rig.Now.AddDays(2)))).Status);
        Assert.Equal(CampaignOperationStatus.InvalidRequest, (await rig.Admin.UpdateScheduleAsync(message.Id, new CampaignScheduleRequest(EndsAt: rig.Now.AddDays(2)))).Status);
    }

    // ---------------- the catalogue shows it ----------------

    [Fact]
    public async Task The_catalogue_shows_the_lower_price_with_the_normal_price_struck_through()
    {
        var rig = Create();
        await rig.Admin.CreateAsync(rig.Discount(20));

        var product = await ShownAt(rig, rig.Harbor);

        Assert.Equal((80m, 100m, 20, 20), (product.Price, product.Mrp, product.DiscountPercent, product.OfferPercent));
        var variant = Assert.Single(product.Variants!, item => item.IsDefault);
        Assert.Equal((80m, 100m, 20, 20), (variant.Price, variant.Mrp, variant.DiscountPercent, variant.OfferPercent));
    }

    [Fact]
    public async Task A_real_mrp_stays_the_struck_through_figure_and_the_saving_grows()
    {
        var rig = Create();
        rig.Kilo.Mrp = 125;
        await rig.Admin.CreateAsync(rig.Discount(20));

        var product = await ShownAt(rig, rig.Harbor);

        Assert.Equal((80m, 125m, 36), (product.Price, product.Mrp, product.DiscountPercent));
    }

    [Fact]
    public async Task Every_size_of_the_product_is_discounted()
    {
        var rig = Create();
        var half = new ProductVariant { ProductId = rig.Tomato.Id, Sku = "TOM-500", Label = "500 g", Price = 60, SortOrder = 1 };
        rig.Data.Variants.Add(half);
        rig.Data.Inventory.Add(new StoreVariantInventory { StoreId = rig.Harbor.Id, VariantId = half.Id, AvailableQuantity = 10 });
        await rig.Admin.CreateAsync(rig.Discount(50));

        var product = await ShownAt(rig, rig.Harbor);

        Assert.Equal([50m, 30m], product.Variants!.Select(variant => variant.Price).OrderByDescending(price => price));
    }

    [Fact]
    public async Task An_offer_changes_prices_at_every_store_whichever_store_made_it()
    {
        var rig = Create();
        await rig.Admin.CreateAsync(rig.Discount(20, stores: [rig.Harbor.Id]));

        Assert.Equal(80m, (await ShownAt(rig, rig.Harbor)).Price);
        Assert.Equal(80m, (await ShownAt(rig, rig.Other)).Price);

        await rig.Admin.CreateAsync(rig.Discount(10));
        Assert.Equal(80m, (await ShownAt(rig, rig.Other)).Price);
    }

    [Fact]
    public async Task Where_two_offers_cover_a_product_the_higher_percent_wins_and_they_do_not_stack()
    {
        var rig = Create();
        await rig.Admin.CreateAsync(rig.Discount(10));
        await rig.Admin.CreateAsync(rig.Discount(30));
        await rig.Admin.CreateAsync(rig.Discount(20));

        Assert.Equal(70m, (await ShownAt(rig, rig.Harbor)).Price);
    }

    [Fact]
    public async Task A_discount_ends_by_the_clock()
    {
        var rig = Create();
        await rig.Admin.CreateAsync(rig.Discount(20, days: 1));

        Assert.Equal(80m, (await ShownAt(rig, rig.Harbor)).Price);
        rig.Clock.Advance(TimeSpan.FromDays(1) + TimeSpan.FromMinutes(1));
        Assert.Equal(100m, (await ShownAt(rig, rig.Harbor)).Price);
    }

    [Fact]
    public async Task Other_products_keep_their_prices()
    {
        var rig = Create();
        var potato = rig.Data.Products.First(product => product.Id != rig.Tomato.Id);
        var before = (await rig.Catalogue.GetCatalogProductAsync(potato.Id))!.Price;
        await rig.Admin.CreateAsync(rig.Discount(50));

        var page = (await rig.Catalogue.GetCatalogProductForStoreAsync(potato.Id, rig.Harbor.Id)).Product!;

        Assert.Equal((before, 0), (page.Price, page.OfferPercent));
    }

    // ---------------- the cart and checkout charge it ----------------

    [Fact]
    public async Task The_cart_takes_the_discounted_price_and_shows_the_normal_one()
    {
        var rig = Create();
        await rig.Admin.CreateAsync(rig.Discount(20));

        var cart = (await rig.Cart.AddItemAsync(rig.Harbor.Id, new AddCartItemRequest(rig.Tomato.Id, 2))).Cart!;

        var line = Assert.Single(cart.Items);
        Assert.Equal((80m, 80m, 100m, 20, 160m), (line.UnitPriceSnapshot, line.CurrentUnitPrice, line.OriginalUnitPrice, line.OfferPercent, line.TotalPrice));
    }

    [Fact]
    public async Task Checkout_charges_the_discounted_price_and_the_receipt_keeps_the_normal_price_as_the_mrp()
    {
        var rig = Create();
        await rig.Admin.CreateAsync(rig.Discount(20));
        await rig.Cart.AddItemAsync(rig.Harbor.Id, new AddCartItemRequest(rig.Tomato.Id, 2));

        var result = await rig.Checkout.CheckoutAsync(rig.Harbor.Id, new CheckoutRequest("12 Main Street", 19.07, 72.87));

        Assert.Equal(CheckoutOperationStatus.Succeeded, result.Status);
        var item = Assert.Single(rig.Data.Orders.Single().Items);
        Assert.Equal((80m, 100m, 160m), (item.UnitPrice, item.UnitMrpSnapshot, item.TotalPrice));
        Assert.Equal(160m, rig.Data.Orders.Single().SubtotalAmount);
    }

    [Fact]
    public async Task When_the_discount_ends_before_checkout_the_customer_is_told_the_price_changed()
    {
        var rig = Create();
        await rig.Admin.CreateAsync(rig.Discount(20, days: 1));
        await rig.Cart.AddItemAsync(rig.Harbor.Id, new AddCartItemRequest(rig.Tomato.Id, 1));
        rig.Clock.Advance(TimeSpan.FromDays(1) + TimeSpan.FromMinutes(1));

        var cart = (await rig.Cart.GetCartAsync(rig.Harbor.Id))!;
        var refused = await rig.Checkout.CheckoutAsync(rig.Harbor.Id, new CheckoutRequest("12 Main Street", 19.07, 72.87));

        Assert.Equal((80m, 100m, null), (cart.Items[0].UnitPriceSnapshot, cart.Items[0].CurrentUnitPrice, cart.Items[0].OriginalUnitPrice));
        Assert.Equal((CheckoutOperationStatus.Conflict, CheckoutReasons.PriceChanged), (refused.Status, refused.Reason));
        Assert.Empty(rig.Data.Orders);

        await rig.Cart.RepriceAsync(rig.Harbor.Id);
        var accepted = await rig.Checkout.CheckoutAsync(rig.Harbor.Id, new CheckoutRequest("12 Main Street", 19.07, 72.87));
        Assert.Equal(CheckoutOperationStatus.Succeeded, accepted.Status);
        Assert.Equal(100m, rig.Data.Orders.Single().Items.Single().UnitPrice);
    }

    [Fact]
    public async Task A_discount_that_starts_after_the_item_was_added_is_applied_by_repricing_and_never_by_the_clients_say_so()
    {
        var rig = Create();
        await rig.Cart.AddItemAsync(rig.Harbor.Id, new AddCartItemRequest(rig.Tomato.Id, 1));
        await rig.Admin.CreateAsync(rig.Discount(25));

        var refused = await rig.Checkout.CheckoutAsync(rig.Harbor.Id, new CheckoutRequest("12 Main Street", 19.07, 72.87));
        await rig.Cart.RepriceAsync(rig.Harbor.Id);
        var accepted = await rig.Checkout.CheckoutAsync(rig.Harbor.Id, new CheckoutRequest("12 Main Street", 19.07, 72.87));

        Assert.Equal(CheckoutReasons.PriceChanged, refused.Reason);
        Assert.Equal(CheckoutOperationStatus.Succeeded, accepted.Status);
        Assert.Equal(75m, rig.Data.Orders.Single().Items.Single().UnitPrice);
    }

    [Fact]
    public async Task A_cart_at_any_store_gets_the_offer_whichever_store_made_it()
    {
        var rig = Create();
        await rig.Admin.CreateAsync(rig.Discount(20, stores: [rig.Harbor.Id]));

        var cart = (await rig.Cart.AddItemAsync(rig.Other.Id, new AddCartItemRequest(rig.Tomato.Id, 1))).Cart!;

        Assert.Equal((80m, 100m), (cart.Items[0].UnitPriceSnapshot, cart.Items[0].OriginalUnitPrice));
    }

    // ---------------- sending and banners ----------------

    [Fact]
    public async Task A_quiet_discount_sends_no_notification_but_is_marked_done()
    {
        var rig = Create();
        var customer = rig.Data.Customers.First();
        customer.OffersEnabled = true;
        await rig.Admin.CreateAsync(rig.Discount(10, notify: false));

        var sent = await rig.Data.PublishDueCampaignsAsync(rig.Now);

        Assert.Equal(1, sent);
        Assert.Empty(rig.Data.Notifications.Where(item => item.Category == NotificationCategories.Offer));
        Assert.NotNull(rig.Data.Campaigns.Single().PublishedAt);
        Assert.Equal(0, rig.Data.Campaigns.Single().RecipientCount);
    }

    [Fact]
    public async Task A_discount_with_a_message_notifies_customers_and_the_notification_carries_the_picture()
    {
        var rig = Create();
        var customer = rig.Data.Customers.First();
        customer.OffersEnabled = true;
        var picture = (await rig.Admin.UploadImageAsync(new MemoryStream(Png()), Png().Length)).Value!;
        await rig.Admin.CreateAsync(rig.Discount(10) with { ImageUrl = picture });

        await rig.Data.PublishDueCampaignsAsync(rig.Now);

        var note = Assert.Single(rig.Data.Notifications, item => item.Category == NotificationCategories.Offer);
        Assert.Equal(picture, note.Campaign!.ImageUrl);
    }

    [Fact]
    public async Task Home_shows_running_discounts_and_picture_messages_for_a_week_and_nothing_cancelled()
    {
        var rig = Create();
        var picture = (await rig.Admin.UploadImageAsync(new MemoryStream(Png()), Png().Length)).Value!;
        var discount = (await rig.Admin.CreateAsync(rig.Discount(20, stores: [rig.Harbor.Id]))).Value!;
        var message = (await rig.Admin.CreateAsync(new CampaignRequest("Diwali", "Sweets in store.", ImageUrl: picture))).Value!;
        var plain = (await rig.Admin.CreateAsync(new CampaignRequest("Plain", "No picture."))).Value!;
        var cancelled = (await rig.Admin.CreateAsync(rig.Discount(5) with { StartsAt = rig.Now.AddHours(1) })).Value!;
        await rig.Admin.CancelAsync(cancelled.Id);

        var atHarbor = await rig.Data.GetActiveOffersAsync(rig.Harbor.Id, rig.Now);
        var atOther = await rig.Data.GetActiveOffersAsync(rig.Other.Id, rig.Now);

        Assert.Equal(new[] { discount.Id, message.Id, plain.Id }.Order(), atHarbor.Select(offer => offer.Id).Order());
        Assert.Equal(new[] { discount.Id, message.Id, plain.Id }.Order(), atOther.Select(offer => offer.Id).Order());
        Assert.Equal([rig.Tomato.Id], atHarbor.Single(offer => offer.Id == discount.Id).ProductIds);
        Assert.Equal([rig.Harbor.Name], atHarbor.Single(offer => offer.Id == discount.Id).Stores.Select(store => store.Name));
        Assert.Empty(atHarbor.Single(offer => offer.Id == message.Id).Stores);
        Assert.Equal(picture, atHarbor.Single(offer => offer.Id == message.Id).ImageUrl);
        Assert.Empty(await rig.Data.GetActiveOffersAsync(rig.Harbor.Id, rig.Now.AddDays(8)));

        // With no store chosen every running offer shows, including one made for a single store.
        var everywhere = await rig.Data.GetActiveOffersAsync((Guid?)null, rig.Now);
        Assert.Equal(new[] { discount.Id, message.Id, plain.Id }.Order(), everywhere.Select(offer => offer.Id).Order());
    }

    [Fact]
    public async Task Only_an_administrator_puts_an_offer_with_a_discount_or_picture_on_the_welcome_screen()
    {
        var rig = Create();

        var staff = await rig.StaffOfHarbor.CreateAsync(rig.Discount(20, stores: [rig.Harbor.Id]) with { ShowOnWelcome = true });
        var words = await rig.Admin.CreateAsync(new CampaignRequest("Plain", "No picture.", ShowOnWelcome: true));
        var featured = (await rig.Admin.CreateAsync(rig.Discount(20, stores: [rig.Harbor.Id]) with { ShowOnWelcome = true })).Value!;
        var ordinary = (await rig.Admin.CreateAsync(rig.Discount(10, stores: [rig.Harbor.Id]))).Value!;

        Assert.Equal(CampaignOperationStatus.Unauthorized, staff.Status);
        Assert.Equal(CampaignOperationStatus.InvalidRequest, words.Status);
        Assert.True(featured.ShowOnWelcome);
        var shown = await rig.Data.GetActiveOffersAsync(rig.Harbor.Id, rig.Now);
        Assert.True(shown.Single(offer => offer.Id == featured.Id).ShowOnWelcome);
        Assert.False(shown.Single(offer => offer.Id == ordinary.Id).ShowOnWelcome);
    }

    [Fact]
    public async Task An_administrator_dresses_a_card_with_an_animation_and_it_reaches_the_app_until_it_is_removed()
    {
        var rig = Create();
        var made = (await rig.Admin.CreateAsync(rig.Discount(20, stores: [rig.Harbor.Id]))).Value!;
        var file = "/media/animations/abc123.json";

        var refused = await rig.StaffOfHarbor.UpdateCardAsync(made.Id, new CampaignCardRequest(null, null, CardAnimationUrl: file));
        var outside = await rig.Admin.UpdateCardAsync(made.Id, new CampaignCardRequest(null, null, CardAnimationUrl: "https://evil.example/a.json"));
        var badColour = await rig.Admin.UpdateCardAsync(made.Id, new CampaignCardRequest(null, null, CardAnimationUrl: file, CardAnimationColor: "red"));
        var set = await rig.Admin.UpdateCardAsync(made.Id, new CampaignCardRequest(null, null, CardAnimationUrl: file, CardAnimationColor: "#b71c1c"));

        Assert.Equal(CampaignOperationStatus.Unauthorized, refused.Status);
        Assert.Equal(CampaignOperationStatus.InvalidRequest, outside.Status);
        Assert.Equal(CampaignOperationStatus.InvalidRequest, badColour.Status);
        Assert.Equal((file, "#B71C1C"), (set.Value!.CardAnimationUrl, set.Value.CardAnimationColor));
        var shown = (await rig.Data.GetActiveOffersAsync(rig.Harbor.Id, rig.Now)).Single(offer => offer.Id == made.Id);
        Assert.Equal((file, "#B71C1C"), (shown.CardAnimationUrl, shown.CardAnimationColor));

        // Changing only the design leaves the animation alone; an empty address removes it.
        Assert.Equal(file, (await rig.Admin.UpdateCardAsync(made.Id, new CampaignCardRequest("diwali", null))).Value!.CardAnimationUrl);
        var removed = await rig.Admin.UpdateCardAsync(made.Id, new CampaignCardRequest("diwali", null, CardAnimationUrl: ""));
        Assert.Null(removed.Value!.CardAnimationUrl);
        Assert.Null(removed.Value.CardAnimationColor);
    }

    [Fact]
    public async Task An_offer_colour_can_be_chosen_without_an_animation_and_removed_again()
    {
        var rig = Create();
        var made = (await rig.Admin.CreateAsync(rig.Discount(20))).Value!;

        var bad = await rig.Admin.UpdateCardAsync(made.Id, new CampaignCardRequest(null, null, CardAnimationColor: "red"));
        var set = await rig.Admin.UpdateCardAsync(made.Id, new CampaignCardRequest(null, null, CardAnimationColor: "#1b5e20"));
        var shown = (await rig.Data.GetActiveOffersAsync(rig.Harbor.Id, rig.Now)).Single(offer => offer.Id == made.Id);
        var cleared = await rig.Admin.UpdateCardAsync(made.Id, new CampaignCardRequest(null, null, CardAnimationColor: ""));

        Assert.Equal(CampaignOperationStatus.InvalidRequest, bad.Status);
        Assert.Equal((null, "#1B5E20"), (set.Value!.CardAnimationUrl, set.Value.CardAnimationColor));
        Assert.Equal("#1B5E20", shown.CardAnimationColor);
        Assert.Null(cleared.Value!.CardAnimationColor);
    }

    [Fact]
    public async Task The_offer_list_shows_the_new_fields_to_the_people_who_may_see_them()
    {
        var rig = Create();
        var mine = (await rig.StaffOfHarbor.CreateAsync(rig.Discount(20))).Value!;
        await rig.StaffOfOther.CreateAsync(rig.Discount(10));

        var staffList = (await rig.StaffOfHarbor.ListAsync()).Value!;
        var adminList = (await rig.Admin.ListAsync()).Value!;

        Assert.Equal([mine.Id], staffList.Select(item => item.Id));
        Assert.Equal(2, adminList.Count);
        Assert.Equal(("Tomato", 20), (staffList[0].Products![0].Name, staffList[0].DiscountPercent));
    }

    [Fact]
    public async Task An_offer_can_be_opened_once_it_has_started_and_not_when_cancelled_or_unpaid_or_scheduled()
    {
        var rig = Create();
        var live = (await rig.Admin.CreateAsync(rig.Discount(20, stores: [rig.Harbor.Id]))).Value!;
        var later = (await rig.Admin.CreateAsync(rig.Discount(20) with { StartsAt = rig.Now.AddHours(2) })).Value!;
        var cancelled = (await rig.Admin.CreateAsync(rig.Discount(20) with { StartsAt = rig.Now.AddHours(2) })).Value!;
        await rig.Admin.CancelAsync(cancelled.Id);

        var opened = await rig.Data.GetOfferAsync(live.Id, rig.Now);

        Assert.True(opened!.Running);
        Assert.Equal([rig.Harbor.Id], opened.Stores.Select(store => store.Id));
        Assert.Equal([rig.Tomato.Id], opened.ProductIds);
        Assert.Null(await rig.Data.GetOfferAsync(later.Id, rig.Now));
        Assert.Null(await rig.Data.GetOfferAsync(cancelled.Id, rig.Now));
        Assert.Null(await rig.Data.GetOfferAsync(Guid.NewGuid(), rig.Now));
        Assert.False((await rig.Data.GetOfferAsync(live.Id, rig.Now.AddDays(4)))!.Running);
        rig.Data.Campaigns.Single(item => item.Id == live.Id).PaymentStatus = PaymentState.Created;
        Assert.Null(await rig.Data.GetOfferAsync(live.Id, rig.Now));
    }

    [Fact]
    public async Task The_notification_tells_the_app_which_offer_to_open()
    {
        var rig = Create();
        rig.Data.Customers.First().OffersEnabled = true;
        var offer = (await rig.Admin.CreateAsync(rig.Discount(10))).Value!;

        await rig.Data.PublishDueCampaignsAsync(rig.Now);

        Assert.Equal(offer.Id, Assert.Single(rig.Data.Notifications, item => item.Category == NotificationCategories.Offer).CampaignId);
    }
    // ---------------- festival card designs ----------------

    [Fact]
    public async Task An_administrator_gives_an_offer_a_festival_card_design_and_it_reaches_the_banner_the_opened_offer_and_the_portal_list()
    {
        var rig = Create();
        var made = (await rig.Admin.CreateAsync(rig.Discount(20, stores: [rig.Harbor.Id]) with { CardDesign = "  Diwali " })).Value!;

        Assert.Equal("diwali", made.CardDesign); // stored in its plain form
        Assert.Equal("diwali", (await rig.Data.GetActiveOffersAsync(rig.Harbor.Id, rig.Now)).Single(offer => offer.Id == made.Id).CardDesign);
        Assert.Equal("diwali", (await rig.Data.GetOfferAsync(made.Id, rig.Now))!.CardDesign);
        Assert.Equal("diwali", (await rig.Admin.ListAsync()).Value!.Single(offer => offer.Id == made.Id).CardDesign);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("plain")]
    [InlineData("PLAIN")]
    public async Task No_design_or_the_word_plain_is_the_plain_banner(string? design)
    {
        var rig = Create();
        var made = (await rig.Admin.CreateAsync(new CampaignRequest("Plain", "No design.", CardDesign: design))).Value!;
        Assert.Null(made.CardDesign);
        Assert.Null((await rig.Data.GetOfferAsync(made.Id, rig.Now))!.CardDesign);
    }

    [Theory]
    [InlineData("diwali")]
    [InlineData("ganesh")]
    [InlineData("navratri")]
    [InlineData("holi")]
    [InlineData("sankranti")]
    [InlineData("padwa")]
    [InlineData("eid")]
    [InlineData("christmas")]
    public async Task Every_one_of_the_eight_designs_is_accepted(string design)
    {
        var rig = Create();
        Assert.Equal(design, (await rig.Admin.CreateAsync(new CampaignRequest("Festival", "Offer.", CardDesign: design))).Value!.CardDesign);
    }

    [Theory]
    [InlineData("onam")]
    [InlineData("diwali; drop table")]
    [InlineData("<b>x</b>")]
    public async Task An_unknown_design_is_refused_and_nothing_is_saved(string design)
    {
        var rig = Create();
        var result = await rig.Admin.CreateAsync(new CampaignRequest("Festival", "Offer.", CardDesign: design));
        Assert.Equal(CampaignOperationStatus.InvalidRequest, result.Status);
        Assert.Empty((await rig.Admin.ListAsync()).Value!);
    }

    [Fact]
    public async Task An_administrator_changes_the_card_design_and_picture_of_an_existing_offer_and_can_clear_them()
    {
        var rig = Create();
        var made = (await rig.Admin.CreateAsync(rig.Discount(20, stores: [rig.Harbor.Id]))).Value!;
        var picture = (await rig.Admin.UploadImageAsync(new MemoryStream(Png()), Png().Length)).Value!;

        var set = await rig.Admin.UpdateCardAsync(made.Id, new CampaignCardRequest(" Holi ", picture));
        var dressed = await rig.Admin.UpdateCardAsync(made.Id, new CampaignCardRequest("holi", picture, " NEW ", "Sparkle"));
        Assert.Equal(("NEW", "sparkle"), (dressed.Value!.Ribbon, dressed.Value.Animation));
        Assert.Equal(CampaignOperationStatus.InvalidRequest, (await rig.Admin.UpdateCardAsync(made.Id, new CampaignCardRequest("holi", picture, Animation: "fire"))).Status);
        Assert.Equal(CampaignOperationStatus.InvalidRequest, (await rig.Admin.UpdateCardAsync(made.Id, new CampaignCardRequest("holi", picture, new string('x', 21)))).Status);
        Assert.Equal(CampaignOperationStatus.Succeeded, set.Status);
        Assert.Equal("holi", set.Value!.CardDesign);
        Assert.Equal(picture, set.Value.ImageUrl);
        Assert.Equal("holi", (await rig.Data.GetOfferAsync(made.Id, rig.Now))!.CardDesign);

        var cleared = await rig.Admin.UpdateCardAsync(made.Id, new CampaignCardRequest("plain", null));
        Assert.Null(cleared.Value!.CardDesign);
        Assert.Null(cleared.Value.ImageUrl);
    }

    [Fact]
    public async Task Changing_a_card_is_refused_for_staff_unknown_designs_foreign_pictures_missing_and_cancelled_offers()
    {
        var rig = Create();
        var made = (await rig.Admin.CreateAsync(rig.Discount(20, stores: [rig.Harbor.Id]))).Value!;

        Assert.Equal(CampaignOperationStatus.Unauthorized, (await rig.StaffOfHarbor.UpdateCardAsync(made.Id, new CampaignCardRequest("diwali", null))).Status);
        Assert.Equal(CampaignOperationStatus.InvalidRequest, (await rig.Admin.UpdateCardAsync(made.Id, new CampaignCardRequest("onam", null))).Status);
        Assert.Equal(CampaignOperationStatus.InvalidRequest, (await rig.Admin.UpdateCardAsync(made.Id, new CampaignCardRequest("diwali", "https://evil.example/a.png"))).Status);
        Assert.Equal(CampaignOperationStatus.NotFound, (await rig.Admin.UpdateCardAsync(Guid.NewGuid(), new CampaignCardRequest("diwali", null))).Status);
        Assert.Null((await rig.Admin.ListAsync()).Value!.Single(offer => offer.Id == made.Id).CardDesign);

        await rig.Admin.CancelAsync(made.Id);
        Assert.Equal(CampaignOperationStatus.Conflict, (await rig.Admin.UpdateCardAsync(made.Id, new CampaignCardRequest("diwali", null))).Status);
    }

    [Fact]
    public async Task Store_staff_cannot_choose_a_design_but_their_ordinary_offers_still_work()
    {
        var rig = Create();

        var refused = await rig.StaffOfHarbor.CreateAsync(new CampaignRequest("Festival", "Offer.", CardDesign: "diwali"));
        var plain = await rig.StaffOfHarbor.CreateAsync(new CampaignRequest("Plain", "Offer."));
        var explicitPlain = await rig.StaffOfHarbor.CreateAsync(new CampaignRequest("Plain 2", "Offer.", CardDesign: "plain"));

        Assert.Equal(CampaignOperationStatus.Unauthorized, refused.Status);
        Assert.Equal(CampaignOperationStatus.Succeeded, plain.Status);
        Assert.Equal(CampaignOperationStatus.Succeeded, explicitPlain.Status); // "plain" is no design at all
    }

    [Fact]
    public async Task A_design_and_an_uploaded_card_picture_are_both_kept_so_the_picture_can_replace_the_built_in_card()
    {
        var rig = Create();
        var picture = (await rig.Admin.UploadImageAsync(new MemoryStream(Png()), Png().Length)).Value!;

        var made = (await rig.Admin.CreateAsync(new CampaignRequest("Diwali", "Sweets.", ImageUrl: picture, CardDesign: "diwali"))).Value!;

        Assert.Equal((picture, "diwali"), (made.ImageUrl, made.CardDesign));
        var active = (await rig.Data.GetActiveOffersAsync(rig.Harbor.Id, rig.Now)).Single(offer => offer.Id == made.Id);
        Assert.Equal((picture, "diwali"), (active.ImageUrl, active.CardDesign));
    }

    [Fact]
    public void The_design_keys_are_the_fourteen_the_apps_and_the_portal_draw()
    {
        Assert.Equal(["diwali", "ganesh", "navratri", "holi", "sankranti", "padwa", "eid", "christmas", "fresh", "weekend", "bigsaver", "combo", "freeship", "newin"], OfferCardDesigns.All);
        Assert.True(OfferCardDesigns.IsKnown(null));
        Assert.False(OfferCardDesigns.IsKnown("DIWALI")); // only the stored, lower-case form
        Assert.Equal("eid", OfferCardDesigns.Normalize(" Eid "));
    }
}
