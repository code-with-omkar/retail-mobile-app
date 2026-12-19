using QuickCommerce.Application.DTOs;
using Xunit;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Application.Services;
using QuickCommerce.Domain;

namespace QuickCommerce.Tests;

/// <summary>Home's sections: defaults, saving, checks and who may change them.</summary>
public sealed class HomeSectionTests
{
    private sealed class FakeStore : IHomeSectionStore
    {
        public List<HomeSection> Rows { get; } = [];
        public Dictionary<Guid, string> Offers { get; } = [];
        public Task<IReadOnlyList<HomeSection>> ListAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<HomeSection>>(Rows.OrderBy(row => row.SortOrder).ToList());
        public Task ReplaceAsync(IReadOnlyList<HomeSection> sections, CancellationToken cancellationToken = default)
        {
            Rows.Clear();
            Rows.AddRange(sections);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyDictionary<Guid, string>> OfferTitlesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyDictionary<Guid, string>>(Offers.Where(item => ids.Contains(item.Key)).ToDictionary());
    }

    private sealed class User(Role role) : ICurrentUserContextResolver
    {
        public Task<UserContext?> ResolveAsync(CancellationToken cancellationToken = default) => Task.FromResult<UserContext?>(new UserContext(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), role));
    }

    private static HomeSectionService Service(FakeStore store, Role role = Role.ApplicationAdmin) => new(store, new User(role));

    private static SaveHomeSectionsRequest All(Func<string, HomeSectionInput>? shape = null) => new(HomeSectionKeys.All.Select(key => shape?.Invoke(key) ?? new HomeSectionInput(key, true)).ToArray());

    [Fact]
    public async Task With_nothing_saved_Home_has_buy_again_and_todays_deals_only()
    {
        var shown = (await Service(new FakeStore()).ForCustomersAsync()).Value!;
        Assert.Equal([HomeSectionKeys.BuyAgain, HomeSectionKeys.TodaysDeals], shown.Select(section => section.Key));
        Assert.All(shown, section => Assert.Equal(("medium", 1, null), (section.BoxSize, section.Rows, section.Background)));
    }

    [Fact]
    public async Task Saved_settings_set_the_order_hide_sections_and_attach_an_offer()
    {
        var (store, offer) = (new FakeStore(), Guid.NewGuid());
        store.Offers[offer] = "Diwali sale";
        var request = new SaveHomeSectionsRequest([
            new(HomeSectionKeys.SpecialOffer, true, "#ffd400", "large", 2, offer),
            new(HomeSectionKeys.OnlyForYou, true, null, "small", 3),
            new(HomeSectionKeys.TodaysDeals, false),
            new(HomeSectionKeys.BuyAgain, true, "#6A1B9A", "medium", 1)
        ]);

        var saved = await Service(store).SaveAsync(request);

        Assert.Equal(HomeSectionStatus.Succeeded, saved.Status);
        var shown = (await Service(store).ForCustomersAsync()).Value!;
        Assert.Equal([HomeSectionKeys.SpecialOffer, HomeSectionKeys.OnlyForYou, HomeSectionKeys.BuyAgain], shown.Select(section => section.Key));
        var special = shown[0];
        Assert.Equal(("#FFD400", "large", 2, offer, "Diwali sale"), (special.Background, special.BoxSize, special.Rows, special.CampaignId, special.CampaignTitle));
        Assert.Equal(4, (await Service(store).ForEditingAsync()).Value!.Count);
    }

    [Fact]
    public async Task Bad_settings_are_refused_and_nothing_is_saved()
    {
        var store = new FakeStore();
        foreach (var bad in new Func<string, HomeSectionInput>[]
        {
            key => new(key, true, BoxSize: "huge"),
            key => new(key, true, Rows: 4),
            key => new(key, true, Background: "red"),
            key => new(key, true, CampaignId: Guid.NewGuid())
        })
        {
            Assert.Equal(HomeSectionStatus.Invalid, (await Service(store).SaveAsync(All(bad))).Status);
        }

        Assert.Equal(HomeSectionStatus.Invalid, (await Service(store).SaveAsync(new SaveHomeSectionsRequest([new(HomeSectionKeys.BuyAgain, true)]))).Status);
        Assert.Empty(store.Rows);
    }

    [Fact]
    public async Task Only_administrators_can_change_Home()
    {
        var store = new FakeStore();
        Assert.Equal(HomeSectionStatus.Forbidden, (await Service(store, Role.Customer).SaveAsync(All())).Status);
        Assert.Equal(HomeSectionStatus.Forbidden, (await Service(store, Role.StoreStaff).SaveAsync(All())).Status);
        Assert.Equal(HomeSectionStatus.Succeeded, (await Service(store, Role.Admin).SaveAsync(All())).Status);
    }
}
