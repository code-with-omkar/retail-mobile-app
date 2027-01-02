using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using QuickCommerce.Infrastructure.Persistence;
using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Application.Services;
using QuickCommerce.Domain;
using QuickCommerce.Infrastructure.Persistence;
using Xunit;

namespace QuickCommerce.Tests;

/// <summary>The rules of a festival, without a database.</summary>
public sealed class FestivalRulesTests
{
    private static SaveFestivalRequest Christmas() => new("Christmas", "ख्रिसमस", new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 31), "#B71C1C", "#FFFFFF", "#FFD400", "confetti", "christmas");

    [Fact]
    public void The_welcome_screen_choice_reaches_the_app_and_is_off_unless_ticked()
    {
        var festival = new Festival { NameEnglish = "a", NameMarathi = "अ", BackgroundColor = "#000000", TextColor = "#FFFFFF", AccentColor = "#FFFFFF", Effect = "none" };

        Assert.False(Christmas().ShowOnWelcome);
        Assert.False(FestivalMapping.Public(festival).ShowOnWelcome);
        festival.ShowOnWelcome = true;
        Assert.True(FestivalMapping.Public(festival).ShowOnWelcome);
    }

    [Fact]
    public void A_complete_festival_is_accepted() => Assert.Null(FestivalRules.Problem(Christmas()));

    [Fact]
    public void Each_wrong_field_is_refused()
    {
        var good = Christmas();
        SaveFestivalRequest[] wrong =
        [
            good with { NameEnglish = " " }, good with { NameMarathi = "" }, good with { NameEnglish = new string('x', 61) }, good with { GreetingEnglish = "<b>" },
            good with { LineMarathi = new string('x', 121) }, good with { EndDate = good.StartDate.AddDays(-1) }, good with { EndDate = good.StartDate.AddDays(60) },
            good with { BackgroundColor = "red" }, good with { TextColor = "#FFF" }, good with { AccentColor = "#GGGGGG" }, good with { Motif = "dragon" },
            good with { Effect = "snow" }, good with { ImageUrl = "https://elsewhere.test/a.jpg" },
        ];

        Assert.All(wrong, request => Assert.NotNull(FestivalRules.Problem(request)));
        Assert.Null(FestivalRules.Problem(good with { EndDate = good.StartDate }));
        Assert.Null(FestivalRules.Problem(good with { EndDate = good.StartDate.AddDays(59), Motif = null, Effect = "none", ImageUrl = "/media/offers/abc123.jpg" }));
    }

    [Fact]
    public void Hard_to_read_colours_are_pointed_out()
    {
        Assert.Equal(21, FestivalRules.Contrast("#000000", "#FFFFFF"), 1);
        Assert.Empty(FestivalRules.Warnings("#B71C1C", "#FFFFFF"));
        Assert.Contains("hard to read", Assert.Single(FestivalRules.Warnings("#FFD400", "#FFFFFF")));
    }

    [Fact]
    public void Two_ranges_overlap_when_they_share_a_day()
    {
        var day = new DateOnly(2026, 12, 20);

        Assert.True(FestivalRules.Overlap(day, day.AddDays(5), day.AddDays(5), day.AddDays(9)));
        Assert.True(FestivalRules.Overlap(day, day.AddDays(9), day.AddDays(2), day.AddDays(3)));
        Assert.False(FestivalRules.Overlap(day, day.AddDays(5), day.AddDays(6), day.AddDays(9)));
    }

    [Fact]
    public void Only_a_store_manager_picks_themes_unless_all_staff_are_allowed()
    {
        UserContext Staff(StaffCategory? category, Guid? store) => new(Guid.NewGuid(), Guid.NewGuid(), store, Role.StoreStaff, category);
        var managers = new FestivalSettings();
        var everyone = new FestivalSettings { AllStaffCanChooseTheme = true };
        var employee = Staff(StaffCategory.StoreEmployee, Guid.NewGuid());

        Assert.True(managers.MayChooseTheme(Staff(StaffCategory.StoreManager, Guid.NewGuid())));
        Assert.False(managers.MayChooseTheme(employee));
        Assert.True(everyone.MayChooseTheme(employee));
        Assert.False(everyone.MayChooseTheme(Staff(StaffCategory.StoreManager, null)));
        Assert.False(everyone.MayChooseTheme(null));
        Assert.False(everyone.MayChooseTheme(new UserContext(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Role.Customer)));
    }

    [Fact]
    public void A_festival_covers_its_days_in_India()
    {
        var festival = new Festival { NameEnglish = "A", NameMarathi = "अ", BackgroundColor = "#000000", TextColor = "#FFFFFF", AccentColor = "#FFFFFF", Effect = "none", StartDate = new(2026, 12, 20), EndDate = new(2026, 12, 31) };

        var (from, until) = FestivalRules.Window(festival);

        Assert.Equal(new DateTime(2026, 12, 19, 18, 30, 0, DateTimeKind.Utc), from);
        Assert.Equal(new DateTime(2026, 12, 31, 18, 30, 0, DateTimeKind.Utc), until);
        Assert.Equal(new DateOnly(2026, 12, 20), FestivalRules.IndianDate(from));
    }

    [Fact]
    public void The_starter_calendar_is_valid_readable_and_never_two_on_a_day()
    {
        var calendar = StarterFestivals.Calendar;

        Assert.All(calendar, entry => Assert.Null(FestivalRules.Problem(entry)));
        Assert.All(calendar, entry => Assert.Empty(FestivalRules.Warnings(entry.BackgroundColor, entry.TextColor)));
        Assert.All(calendar, entry => Assert.Matches("[\u0900-\u097F]", entry.NameMarathi + entry.GreetingMarathi));
        Assert.All(calendar.Zip(calendar.Skip(1)), pair => Assert.True(pair.First.EndDate < pair.Second.StartDate));
    }

    [Fact]
    public void Starter_festivals_are_off_unless_asked_for()
    {
        StarterFestivalSettings Read(params (string Key, string Value)[] values) => StarterFestivalSettings.From(
            new ConfigurationBuilder().AddInMemoryCollection(values.ToDictionary(item => item.Key, item => (string?)item.Value)).Build());

        Assert.Equal(new StarterFestivalSettings(), Read());
        Assert.True(Read(("Bootstrap:Festivals:Enabled", "true"), ("Bootstrap:Festivals:Publish", "true")).Publish);
        Assert.Throws<InvalidOperationException>(() => Read(("Bootstrap:Festivals:Enabled", "yes")));
    }

    [Theory]
    [InlineData(30, "2026-12-25", false, true)]
    [InlineData(30, "", true, true)]
    [InlineData(30, "2026-12-25", true, false)]
    [InlineData(30, "25-12-2026", false, false)]
    [InlineData(0, null, false, false)]
    [InlineData(181, null, false, false)]
    public void The_preview_date_is_for_testing_only(int days, string? preview, bool production, bool accepted)
    {
        var settings = new FestivalSettings { UpcomingDays = days, PreviewDate = preview };

        var refused = Record.Exception(() => settings.Validate(production));

        Assert.Equal(accepted, refused is null);
    }
}

/// <summary>The calendar over HTTP (opt-in, disposable database). Each test uses years of its own, so published festivals do not collide.</summary>
[Collection("SqlServer")]
public sealed class FestivalHttpTests : IClassFixture<ApiHarness>
{
    private static readonly Guid Store = Guid.Parse("30000000-0000-0000-0000-000000000001");
    private static readonly Guid Manager = Guid.Parse("40000000-0000-0000-0000-000000000007");
    private static readonly Guid Employee = Guid.Parse("40000000-0000-0000-0000-000000000008");
    private readonly ApiHarness api;

    public FestivalHttpTests(ApiHarness api) => this.api = api;

    private static object Body(string name, DateOnly start, DateOnly end, string background = "#B71C1C") => new
    {
        nameEnglish = name, nameMarathi = "ख्रिसमस", startDate = start, endDate = end, backgroundColor = background, textColor = "#FFFFFF", accentColor = "#FFD400",
        effect = "Confetti", motif = "Christmas", greetingEnglish = "Merry Christmas",
    };

    private static async Task<JsonElement> Data(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, text);
        return JsonDocument.Parse(text).RootElement.GetProperty("data").Clone();
    }

    private async Task CleanAsync(int year)
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuickCommerceDbContext>();
        var from = new DateOnly(year, 1, 1);
        var old = db.Campaigns.Where(item => item.Festival != null && item.Festival.StartDate >= from && item.Festival.StartDate < from.AddYears(2));
        await old.ExecuteDeleteAsync();
        await db.Festivals.Where(item => item.StartDate >= new DateOnly(year, 1, 1) && item.StartDate < new DateOnly(year + 2, 1, 1)).ExecuteDeleteAsync();
    }

    [Fact]
    public async Task An_administrator_makes_publishes_copies_and_switches_off_a_festival()
    {
        if (ApiHarness.ConnectionString is null) { return; }
        await api.PrepareAsync();
        await CleanAsync(2040);
        using var admin = await api.ClientAsync(ApiHarness.Admin);
        try
        {
            var made = await Data(await admin.PostAsJsonAsync("/api/admin/festivals", Body("Christmas", new(2040, 12, 20), new(2040, 12, 31))));
            var id = made.GetProperty("id").GetGuid();
            Assert.Equal("Draft", made.GetProperty("status").GetString());
            Assert.Equal("christmas", made.GetProperty("motif").GetString());
            Assert.Equal("confetti", made.GetProperty("effect").GetString());
            Assert.Equal("2040-12-20", made.GetProperty("startDate").GetString());

            var published = await Data(await admin.PostAsync($"/api/admin/festivals/{id}/publish", null));
            Assert.Equal("Published", published.GetProperty("status").GetString());

            // A second festival may share days as a draft, but cannot be published over the first, nor moved onto it once published.
            var other = await Data(await admin.PostAsJsonAsync("/api/admin/festivals", Body("New Year", new(2040, 12, 31), new(2040, 12, 31))));
            var otherId = other.GetProperty("id").GetGuid();
            using var clash = await admin.PostAsync($"/api/admin/festivals/{otherId}/publish", null);
            Assert.Equal(HttpStatusCode.Conflict, clash.StatusCode);
            Assert.Contains("Christmas", await clash.Content.ReadAsStringAsync());
            await Data(await admin.PutAsJsonAsync($"/api/admin/festivals/{otherId}", Body("New Year", new(2040, 11, 1), new(2040, 11, 2))));
            await Data(await admin.PostAsync($"/api/admin/festivals/{otherId}/publish", null));
            using var moved = await admin.PutAsJsonAsync($"/api/admin/festivals/{otherId}", Body("New Year", new(2040, 12, 25), new(2040, 12, 26)));
            Assert.Equal(HttpStatusCode.Conflict, moved.StatusCode);
            var listed = (await Data(await admin.GetAsync("/api/admin/festivals"))).EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == otherId);
            Assert.Equal("2040-11-01", listed.GetProperty("startDate").GetString());

            var copy = await Data(await admin.PostAsync($"/api/admin/festivals/{id}/copy", null));
            Assert.Equal("2041-12-20", copy.GetProperty("startDate").GetString());
            Assert.Equal("Draft", copy.GetProperty("status").GetString());

            Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"/api/admin/festivals/{id}")).StatusCode);
            Assert.Equal("Off", (await Data(await admin.PostAsync($"/api/admin/festivals/{id}/switch-off", null))).GetProperty("status").GetString());
            await Data(await admin.DeleteAsync($"/api/admin/festivals/{copy.GetProperty("id").GetGuid()}"));

            using var wrong = await admin.PostAsJsonAsync("/api/admin/festivals", Body("Bad", new(2040, 5, 2), new(2040, 5, 1)));
            Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        }
        finally
        {
            await CleanAsync(2040);
        }
    }

    [Fact]
    public async Task Staff_and_the_app_see_only_what_is_published_counted_from_the_preview_date()
    {
        if (ApiHarness.ConnectionString is null) { return; }
        await api.PrepareAsync();
        await CleanAsync(2045);
        using var server = api.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["Festivals:PreviewDate"] = "2045-12-22", ["Festivals:UpcomingDays"] = "20" })));
        async Task<HttpClient> As(Guid? user)
        {
            var client = server.CreateClient();
            if (user is { } id)
            {
                using var scope = server.Services.CreateScope();
                var session = await scope.ServiceProvider.GetRequiredService<ISessionIssuer>().IssueAsync(id, "127.0.0.1");
                client.DefaultRequestHeaders.Authorization = new("Bearer", session.Response!.AccessToken);
            }

            return client;
        }

        using var admin = await As(ApiHarness.Admin);
        using var staff = await As(Manager);
        using var customer = await As(ApiHarness.Customer);
        using var anyone = await As(null);
        try
        {
            async Task<Guid> Make(string name, DateOnly start, DateOnly end, bool publish)
            {
                var id = (await Data(await admin.PostAsJsonAsync("/api/admin/festivals", Body(name, start, end)))).GetProperty("id").GetGuid();
                if (publish)
                {
                    await Data(await admin.PostAsync($"/api/admin/festivals/{id}/publish", null));
                }

                return id;
            }

            await Make("Now", new(2045, 12, 20), new(2045, 12, 24), publish: true);
            await Make("Soon", new(2046, 1, 5), new(2046, 1, 6), publish: true);
            await Make("Far", new(2046, 3, 1), new(2046, 3, 2), publish: true);
            await Make("Hidden", new(2045, 12, 26), new(2045, 12, 27), publish: false);
            using var over = await admin.PostAsync($"/api/admin/festivals/{await Make("Over", new(2045, 12, 1), new(2045, 12, 2), publish: false)}/publish", null);
            Assert.Equal(HttpStatusCode.BadRequest, over.StatusCode);

            var calendar = await Data(await anyone.GetAsync($"/api/offers/festivals?storeId={Store}"));
            Assert.Equal("2045-12-22", calendar.GetProperty("today").GetString());
            Assert.Equal("Now", calendar.GetProperty("current").GetProperty("nameEnglish").GetString());
            Assert.Equal(["Soon"], calendar.GetProperty("upcoming").EnumerateArray().Select(item => item.GetProperty("nameEnglish").GetString()));
            Assert.False(calendar.GetProperty("current").TryGetProperty("status", out _));

            var forStaff = await Data(await staff.GetAsync("/api/festivals"));
            Assert.Equal(["Now", "Soon"], forStaff.EnumerateArray().Select(item => item.GetProperty("nameEnglish").GetString()));

            Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync("/api/admin/festivals")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await staff.PostAsJsonAsync("/api/admin/festivals", Body("Mine", new(2045, 6, 1), new(2045, 6, 2)))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/festivals")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await anyone.GetAsync("/api/festivals")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await anyone.GetAsync($"/api/offers/festivals?storeId={Guid.NewGuid()}")).StatusCode);
        }
        finally
        {
            await CleanAsync(2045);
        }
    }

    [Fact]
    public async Task A_store_manager_puts_a_published_theme_on_an_offer_inside_the_festival_dates()
    {
        if (ApiHarness.ConnectionString is null) { return; }
        await api.PrepareAsync();
        // An offer cannot start more than a year ahead, so these dates follow today's.
        var first = FestivalRules.IndianDate(DateTime.UtcNow).AddDays(60);
        var last = first.AddDays(11);
        await CleanAsync(first.Year);
        using var server = api.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["Festivals:PreviewDate"] = first.AddDays(-10).ToString("yyyy-MM-dd"), ["Festivals:UpcomingDays"] = "30" })));
        async Task<HttpClient> As(Guid user)
        {
            var client = server.CreateClient();
            using var scope = server.Services.CreateScope();
            var session = await scope.ServiceProvider.GetRequiredService<ISessionIssuer>().IssueAsync(user, "127.0.0.1");
            client.DefaultRequestHeaders.Authorization = new("Bearer", session.Response!.AccessToken);
            return client;
        }

        using var admin = await As(ApiHarness.Admin);
        using var manager = await As(Manager);
        using var employee = await As(Employee);
        var feeBefore = (await Data(await admin.GetAsync("/api/admin/offer-fees"))).GetProperty("defaultPaise").GetInt32();
        try
        {
            await Data(await admin.PutAsJsonAsync("/api/admin/offer-fees/default", new { amountPaise = 0 }));
            await Data(await admin.PutAsJsonAsync($"/api/admin/offer-fees/stores/{Store}", new { amountPaise = (int?)null }));
            var festival = (await Data(await admin.PostAsJsonAsync("/api/admin/festivals", Body("Christmas", first, last)))).GetProperty("id").GetGuid();
            var product = (await Data(await manager.GetAsync("/api/admin/campaigns/products"))).EnumerateArray().First().GetProperty("id").GetGuid();
            object Offer(DateTime? start = null, DateTime? end = null, Guid? theme = null) => new
            {
                titleEn = "Festive saving", notify = false, discountPercent = 10, productIds = new[] { product }, startsAt = start, endsAt = end, festivalId = theme ?? festival,
            };
            async Task Refused(HttpClient who, object offer, HttpStatusCode status, string says)
            {
                using var response = await who.PostAsJsonAsync("/api/admin/campaigns", offer);
                Assert.Equal(status, response.StatusCode);
                if (says.Length > 0) { Assert.Contains(says, await response.Content.ReadAsStringAsync()); }
            }

            // A draft cannot be chosen.
            await Refused(manager, Offer(), HttpStatusCode.BadRequest, "not available");
            await Data(await admin.PostAsync($"/api/admin/festivals/{festival}/publish", null));

            Assert.Equal(["Christmas"], (await Data(await manager.GetAsync("/api/festivals"))).EnumerateArray().Select(item => item.GetProperty("nameEnglish").GetString()));
            Assert.Empty((await Data(await employee.GetAsync("/api/festivals"))).EnumerateArray());
            await Refused(employee, Offer(), HttpStatusCode.Forbidden, "");
            await Refused(manager, Offer(theme: Guid.NewGuid()), HttpStatusCode.BadRequest, "not available");
            // Midnight in India at the start of a day, as UTC.
            DateTime Midnight(DateOnly day) => day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-5.5);
            await Refused(manager, Offer(start: Midnight(first.AddDays(-2))), HttpStatusCode.BadRequest, "Dates must be inside Christmas");
            await Refused(manager, Offer(end: Midnight(last.AddDays(2))), HttpStatusCode.BadRequest, "Dates must be inside Christmas");

            // Without dates the offer runs for the festival: midnight to midnight in India.
            var made = await Data(await manager.PostAsJsonAsync("/api/admin/campaigns", Offer()));
            var offerId = made.GetProperty("id").GetGuid();
            Assert.Equal(festival, made.GetProperty("festivalId").GetGuid());
            Assert.Equal("Christmas", made.GetProperty("festivalName").GetString());
            Assert.Equal("christmas", made.GetProperty("cardDesign").GetString());
            Assert.Equal(Midnight(first), made.GetProperty("startsAt").GetDateTime().ToUniversalTime());
            Assert.Equal(Midnight(last.AddDays(1)), made.GetProperty("endsAt").GetDateTime().ToUniversalTime());

            // Customers see the theme while it is published, and a plain offer once it is switched off.
            async Task<(string? Design, bool Themed)> SeenAsync()
            {
                using var scope = server.Services.CreateScope();
                var offer = await scope.ServiceProvider.GetRequiredService<IOfferDiscountLookup>().GetOfferAsync(offerId, Midnight(first.AddDays(2)));
                return (offer!.CardDesign, offer.Festival is not null);
            }

            Assert.Equal(("christmas", true), await SeenAsync());
            await Data(await admin.PostAsync($"/api/admin/festivals/{festival}/switch-off", null));
            Assert.Equal(((string?)null, false), await SeenAsync());
            await Refused(manager, Offer(), HttpStatusCode.BadRequest, "not available");

            // An administrator choosing another card takes the festival theme off the offer.
            var changed = await Data(await admin.PutAsJsonAsync($"/api/admin/campaigns/{offerId}/card", new { cardDesign = "diwali" }));
            Assert.Equal(JsonValueKind.Null, changed.GetProperty("festivalId").ValueKind);
            Assert.Equal(("diwali", false), await SeenAsync());
        }
        finally
        {
            using (var scope = server.Services.CreateScope())
            {
                await scope.ServiceProvider.GetRequiredService<QuickCommerceDbContext>().Campaigns.Where(item => item.TitleEn == "Festive saving").ExecuteDeleteAsync();
            }

            await admin.PutAsJsonAsync("/api/admin/offer-fees/default", new { amountPaise = feeBefore });
            await CleanAsync(first.Year);
        }
    }

    [Fact]
    public async Task Starter_festivals_are_added_once_leaving_existing_ones_alone()
    {
        if (ApiHarness.ConnectionString is null) { return; }
        await api.PrepareAsync();
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuickCommerceDbContext>();
        var organization = (await db.Stores.SingleAsync(item => item.Id == Store)).OrganizationId;
        var names = StarterFestivals.Calendar.Select(entry => entry.NameEnglish).ToArray();
        async Task CleanStartersAsync()
        {
            await db.Campaigns.Where(item => item.Festival != null && item.Festival.StartDate < new DateOnly(2028, 1, 1)).ExecuteDeleteAsync();
            await db.Festivals.Where(item => item.StartDate < new DateOnly(2028, 1, 1)).ExecuteDeleteAsync();
            db.ChangeTracker.Clear();
        }

        await CleanStartersAsync();
        try
        {
            var starter = new StarterFestivals(db, scope.ServiceProvider.GetRequiredService<IFestivalStore>());
            Assert.Equal((0, 0), await starter.EnsureAsync(new StarterFestivalSettings(), new(2026, 12, 1)));

            // The business already has its own Christmas, published for longer: it stays, and nothing is published over it.
            db.Festivals.Add(new Festival { OrganizationId = organization, NameEnglish = "christmas", NameMarathi = "नाताळ", StartDate = new(2026, 12, 20), EndDate = new(2026, 12, 31), BackgroundColor = "#000000", TextColor = "#FFFFFF", AccentColor = "#FFFFFF", Effect = "none", Status = Festival.Published });
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
            var on = new StarterFestivalSettings(true, true, organization);

            // On 15 January: Christmas and New Year are over, Sankranti is running.
            var (added, published) = await starter.EnsureAsync(on, new(2027, 1, 15));
            Assert.Equal((3, 3), (added, published));
            // Earlier in the year the New Year entry is added but shares days with the business's Christmas, so it stays a draft.
            Assert.Equal((1, 0), await starter.EnsureAsync(on, new(2026, 12, 1)));
            Assert.Equal((0, 0), await starter.EnsureAsync(on, new(2026, 12, 1)));

            var all = await db.Festivals.AsNoTracking().Where(item => item.StartDate < new DateOnly(2028, 1, 1)).ToListAsync();
            Assert.Equal(names.Length, all.Count);
            Assert.Equal(new DateOnly(2026, 12, 31), all.Single(item => item.NameEnglish == "christmas").EndDate);
            Assert.Equal(Festival.Draft, all.Single(item => item.NameEnglish == "New Year").Status);
        }
        finally
        {
            await CleanStartersAsync();
        }
    }
}
