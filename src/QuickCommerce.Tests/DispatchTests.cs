using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Application.Services;
using QuickCommerce.Domain;
using Xunit;

namespace QuickCommerce.Tests;

/// <summary>Automatic delivery offers: who is asked first, who is skipped, what an administrator may change, and going on duty.</summary>
public sealed class DispatchTests
{
    private sealed class Clock(DateTime start) : TimeProvider
    {
        public DateTime Now { get; set; } = start;
        public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(Now, DateTimeKind.Utc));
    }

    private sealed class User(UserContext? context) : ICurrentUserContextResolver
    {
        public Task<UserContext?> ResolveAsync(CancellationToken cancellationToken = default) => Task.FromResult(context);
    }

    private sealed class Alerts : IDeliveryAlerts
    {
        public List<Guid> Asked { get; } = [];
        public void Assigned(Guid partnerId, Guid orderId, string orderNumber)
        {
        }

        public void Offered(Guid partnerId, Guid orderId) => Asked.Add(partnerId);
    }

    /// <summary>The shop sits at 19.0, 73.0. Partners and customers are placed in km north of it (1 km is about 0.009 degrees).</summary>
    private sealed class FakeStore : IDispatchStore
    {
        public static readonly Guid Organization = Guid.NewGuid();
        public DispatchSettings Settings { get; set; } = new() { Enabled = true };
        public Dictionary<Guid, PartnerDuty> Duty { get; } = [];
        public List<DeliveryOffer> Offers { get; } = [];
        public Dictionary<Guid, int> Active { get; } = [];
        public List<WaitingOrder> Orders { get; } = [];
        public HashSet<Guid> Taken { get; } = [];

        public Task<DispatchSettings> GetSettingsAsync(CancellationToken cancellationToken = default) => Task.FromResult(Settings);

        public Task SaveSettingsAsync(DispatchSettings settings, CancellationToken cancellationToken = default)
        {
            Settings = settings;
            return Task.CompletedTask;
        }

        public Task<PartnerDuty?> GetDutyAsync(Guid partnerId, CancellationToken cancellationToken = default) => Task.FromResult(Duty.GetValueOrDefault(partnerId));

        public Task SaveDutyAsync(PartnerDuty duty, CancellationToken cancellationToken = default)
        {
            Duty[duty.PartnerId] = duty;
            return Task.CompletedTask;
        }

        public Task<int> CloseStaleOffersAsync(DateTime now, CancellationToken cancellationToken = default)
        {
            var count = 0;
            foreach (var offer in Offers.Where(item => item.Outcome == OfferOutcomes.Pending))
            {
                if (Taken.Contains(offer.OrderId)) { offer.Outcome = OfferOutcomes.Withdrawn; count++; }
                else if (offer.ExpiresAt <= now) { offer.Outcome = OfferOutcomes.Expired; count++; }
            }

            return Task.FromResult(count);
        }

        public Task<IReadOnlyList<WaitingOrder>> OrdersToOfferAsync(int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<WaitingOrder>>(Orders.Where(order => !Taken.Contains(order.OrderId) && !Offers.Any(offer => offer.OrderId == order.OrderId && offer.Outcome == OfferOutcomes.Pending)).Take(take).ToArray());

        public Task<IReadOnlyList<Guid>> AskedAsync(Guid orderId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>(Offers.Where(offer => offer.OrderId == orderId).Select(offer => offer.PartnerId).Distinct().ToArray());

        public Task<IReadOnlyList<DispatchCandidate>> CandidatesAsync(Guid organizationId, DateTime locationSince, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DispatchCandidate>>(Duty.Values
                .Where(duty => duty.OnDuty && duty.LocationAt >= locationSince)
                .Select(duty => new DispatchCandidate(duty.PartnerId, Organization, duty.Latitude, duty.Longitude, Active.GetValueOrDefault(duty.PartnerId), Offers.Any(offer => offer.PartnerId == duty.PartnerId && offer.Outcome == OfferOutcomes.Pending)))
                .ToArray());

        public Task AddOfferAsync(DeliveryOffer offer, CancellationToken cancellationToken = default)
        {
            Offers.Add(offer);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<(DeliveryOffer Offer, Order Order, Store Store)>> PendingForPartnerAsync(Guid partnerId, DateTime now, CancellationToken cancellationToken = default)
        {
            var store = new Store { Name = "Harbor Point", Address = "Sector 1", OrganizationId = Organization };
            var rows = Offers
                .Where(offer => offer.PartnerId == partnerId && offer.Outcome == OfferOutcomes.Pending && offer.ExpiresAt > now)
                .Select(offer => (offer, new Order { Id = offer.OrderId, OrderNumber = "X", DeliveryAddress = "Flat 1", TotalAmount = 250 }, store))
                .ToArray();
            return Task.FromResult<IReadOnlyList<(DeliveryOffer, Order, Store)>>(rows);
        }

        public Task<DeliveryChangeStatus?> AcceptAsync(Guid offerId, Guid partnerId, string otp, DateTime now, CancellationToken cancellationToken = default)
        {
            var offer = Offers.SingleOrDefault(item => item.Id == offerId && item.PartnerId == partnerId && item.Outcome == OfferOutcomes.Pending && item.ExpiresAt > now);
            if (offer is null || !Taken.Add(offer.OrderId)) return Task.FromResult<DeliveryChangeStatus?>(null);
            offer.Outcome = OfferOutcomes.Accepted;
            return Task.FromResult<DeliveryChangeStatus?>(DeliveryChangeStatus.Succeeded);
        }

        public Task<bool> DeclineAsync(Guid offerId, Guid partnerId, DateTime now, CancellationToken cancellationToken = default)
        {
            var offer = Offers.SingleOrDefault(item => item.Id == offerId && item.PartnerId == partnerId && item.Outcome == OfferOutcomes.Pending && item.ExpiresAt > now);
            if (offer is null) return Task.FromResult(false);
            offer.Outcome = OfferOutcomes.Declined;
            return Task.FromResult(true);
        }
    }

    private static readonly DateTime Start = new(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);
    private const double Shop = 19.0, ShopLng = 73.0;
    private static double North(double km) => Shop + km * 0.009;

    private static DispatchService As(FakeStore store, Clock clock, Alerts? alerts = null, Role role = Role.DeliveryPartner, Guid? userId = null) =>
        new(store, new User(new UserContext(userId ?? Guid.NewGuid(), FakeStore.Organization, null, role)), clock, alerts);

    private static Guid Partner(FakeStore store, Clock clock, double kmNorth, bool onDuty = true, double minutesAgo = 0)
    {
        var id = Guid.NewGuid();
        store.Duty[id] = new PartnerDuty { PartnerId = id, OnDuty = onDuty, Latitude = North(kmNorth), Longitude = ShopLng, LocationAt = clock.Now.AddMinutes(-minutesAgo) };
        return id;
    }

    private static Guid Order(FakeStore store, double customerKm = 3)
    {
        var order = new WaitingOrder(Guid.NewGuid(), Guid.NewGuid(), FakeStore.Organization, Shop, ShopLng, North(customerKm), ShopLng, Start);
        store.Orders.Add(order);
        return order.OrderId;
    }

    [Fact]
    public async Task Nothing_is_offered_while_dispatch_is_switched_off()
    {
        var (store, clock) = (new FakeStore { Settings = new DispatchSettings { Enabled = false } }, new Clock(Start));
        Partner(store, clock, 1);
        Order(store);
        Assert.Equal(0, await As(store, clock).RunAsync());
        Assert.Empty(store.Offers);
    }

    [Fact]
    public async Task The_nearest_partner_is_asked_first_then_the_next_after_a_decline_or_when_time_runs_out()
    {
        var (store, clock, alerts) = (new FakeStore(), new Clock(Start), new Alerts());
        var far = Partner(store, clock, 3);
        var near = Partner(store, clock, 0.5);
        var middle = Partner(store, clock, 2);
        var order = Order(store);
        var service = As(store, clock, alerts);

        Assert.Equal(1, await service.RunAsync());
        Assert.Equal([near], alerts.Asked);
        Assert.Equal(0, await service.RunAsync());

        var offerId = store.Offers.Single().Id;
        Assert.Equal(DispatchStatus.Succeeded, (await As(store, clock, userId: near).DeclineAsync(offerId)).Status);
        Assert.Equal(1, await service.RunAsync());
        Assert.Equal([near, middle], alerts.Asked);

        clock.Now = Start.AddSeconds(60);
        Assert.Equal(1, await service.RunAsync());
        Assert.Equal([near, middle, far], alerts.Asked);

        clock.Now = Start.AddSeconds(200);
        Assert.Equal(0, await service.RunAsync());
        Assert.Equal(3, store.Offers.Count(item => item.OrderId == order));
    }

    [Fact]
    public async Task A_partner_too_far_from_the_store_or_offline_or_stale_or_busy_is_skipped_and_so_is_an_order_too_far_from_the_store()
    {
        var (store, clock, alerts) = (new FakeStore { Settings = new DispatchSettings { Enabled = true, MaxPartnerToStoreKm = 4, MaxStoreToCustomerKm = 6, MaxActiveDeliveries = 2 } }, new Clock(Start), new Alerts());
        Partner(store, clock, 4.5);
        Partner(store, clock, 1, onDuty: false);
        Partner(store, clock, 1, minutesAgo: 10);
        store.Active[Partner(store, clock, 1)] = 2;
        Order(store);
        Assert.Equal(0, await As(store, clock, alerts).RunAsync());

        var free = Partner(store, clock, 3.9);
        Order(store, customerKm: 6.5);
        Assert.Equal(1, await As(store, clock, alerts).RunAsync());
        Assert.Equal([free], alerts.Asked);
    }

    [Fact]
    public async Task Accepting_gives_the_order_once_and_a_second_partner_or_a_late_answer_is_too_late()
    {
        var (store, clock) = (new FakeStore(), new Clock(Start));
        var first = Partner(store, clock, 1);
        var second = Partner(store, clock, 2);
        var order = Order(store);
        await As(store, clock).RunAsync();
        var offer = store.Offers.Single();

        var seen = (await As(store, clock, userId: first).MyOffersAsync()).Value!.Single();
        Assert.Equal((offer.Id, order, "Harbor Point"), (seen.OfferId, seen.OrderId, seen.StoreName));
        Assert.Empty((await As(store, clock, userId: second).MyOffersAsync()).Value!);

        Assert.Equal(DispatchStatus.Gone, (await As(store, clock, userId: second).AcceptAsync(offer.Id)).Status);
        clock.Now = Start.AddSeconds(100);
        Assert.Equal(DispatchStatus.Gone, (await As(store, clock, userId: first).AcceptAsync(offer.Id)).Status);

        clock.Now = Start;
        var accepted = await As(store, clock, userId: first).AcceptAsync(offer.Id);
        Assert.Equal((DispatchStatus.Succeeded, order), (accepted.Status, accepted.Value!.OrderId));
        Assert.Equal(DispatchStatus.Gone, (await As(store, clock, userId: first).AcceptAsync(offer.Id)).Status);
    }

    [Fact]
    public async Task An_offer_is_withdrawn_when_the_store_gives_the_order_to_someone_by_name()
    {
        var (store, clock, alerts) = (new FakeStore(), new Clock(Start), new Alerts());
        Partner(store, clock, 1);
        var order = Order(store);
        await As(store, clock, alerts).RunAsync();
        store.Taken.Add(order);
        await As(store, clock, alerts).RunAsync();
        Assert.Equal(OfferOutcomes.Withdrawn, store.Offers.Single().Outcome);
        Assert.Single(alerts.Asked);
    }

    [Fact]
    public async Task Only_administrators_change_the_settings_and_the_values_are_checked()
    {
        var (store, clock) = (new FakeStore(), new Clock(Start));
        var ok = new SaveDispatchSettingsRequest(true, 6, 9, 30, 2);
        Assert.Equal(DispatchStatus.Forbidden, (await As(store, clock, role: Role.StoreStaff).SaveSettingsAsync(ok)).Status);
        Assert.Equal(DispatchStatus.Forbidden, (await As(store, clock, role: Role.DeliveryPartner).GetSettingsAsync()).Status);
        Assert.Equal(DispatchStatus.Succeeded, (await As(store, clock, role: Role.Admin).SaveSettingsAsync(ok)).Status);
        Assert.Equal((true, 6d, 9d, 30, 2), (store.Settings.Enabled, store.Settings.MaxPartnerToStoreKm, store.Settings.MaxStoreToCustomerKm, store.Settings.AcceptSeconds, store.Settings.MaxActiveDeliveries));

        foreach (var bad in new[] { ok with { MaxPartnerToStoreKm = 0 }, ok with { MaxPartnerToStoreKm = 101 }, ok with { MaxStoreToCustomerKm = -1 }, ok with { AcceptSeconds = 5 }, ok with { AcceptSeconds = 601 }, ok with { MaxActiveDeliveries = 0 } })
        {
            Assert.Equal(DispatchStatus.Invalid, (await As(store, clock, role: Role.Admin).SaveSettingsAsync(bad)).Status);
        }
    }

    [Fact]
    public async Task Going_on_duty_needs_a_position_and_location_updates_count_only_while_on_duty()
    {
        var (store, clock) = (new FakeStore(), new Clock(Start));
        var me = Guid.NewGuid();
        var service = As(store, clock, userId: me);
        Assert.Equal(DispatchStatus.Invalid, (await service.SetDutyAsync(new DutyRequest(true))).Status);
        Assert.Equal(DispatchStatus.Invalid, (await service.SetDutyAsync(new DutyRequest(true, 0, 0))).Status);
        Assert.Equal(DispatchStatus.Invalid, (await service.SetDutyAsync(new DutyRequest(true, 91, 10))).Status);

        Assert.Null(store.Duty.GetValueOrDefault(me));
        Assert.False((await service.UpdateLocationAsync(new LocationRequest(19, 73))).Value!.OnDuty);
        Assert.Null(store.Duty.GetValueOrDefault(me));

        Assert.True((await service.SetDutyAsync(new DutyRequest(true, 19, 73))).Value!.OnDuty);
        clock.Now = Start.AddMinutes(1);
        await service.UpdateLocationAsync(new LocationRequest(19.01, 73.01));
        Assert.Equal((19.01, Start.AddMinutes(1)), (store.Duty[me].Latitude, store.Duty[me].LocationAt));

        Assert.False((await service.SetDutyAsync(new DutyRequest(false))).Value!.OnDuty);
        await service.UpdateLocationAsync(new LocationRequest(19.5, 73.5));
        Assert.Equal(19.01, store.Duty[me].Latitude);

        Assert.Equal(DispatchStatus.Forbidden, (await As(store, clock, role: Role.Customer).SetDutyAsync(new DutyRequest(false))).Status);
    }
}
