using Microsoft.EntityFrameworkCore;
using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Application.Services;
using QuickCommerce.Domain;
using QuickCommerce.Infrastructure.Persistence;
using Xunit;
using static QuickCommerce.Tests.CheckoutEfIntegrationTests;

namespace QuickCommerce.Tests;

/// <summary>Automatic delivery offers against a real SQL Server (opt-in, like the other SQL tests): the queries, and that only one partner can take an order.</summary>
[Collection("SqlServer")]
public sealed class DispatchEfTests
{
    private sealed class Who(UserContext context) : ICurrentUserContextResolver
    {
        public Task<UserContext?> ResolveAsync(CancellationToken cancellationToken = default) => Task.FromResult<UserContext?>(context);
    }

    private static DispatchService As(QuickCommerceDbContext db, Guid organization, Guid userId, Role role) => new(new EfDispatchStore(db), new Who(new UserContext(userId, organization, null, role)), TimeProvider.System);

    [Fact]
    public async Task The_nearest_partner_is_offered_the_order_and_only_one_of_two_partners_can_accept_it()
    {
        if (ConnectionString is null) { return; }
        await using var world = await World.CreateAsync(1, 10);
        Guid organization, customerUser;
        await using (var db = world.Db())
        {
            organization = await db.Stores.Where(store => store.Id == world.Store.Id).Select(store => store.OrganizationId).SingleAsync();
            customerUser = await db.Customers.Where(customer => customer.Id == world.CustomerIds[0]).Select(customer => customer.UserId).SingleAsync();
        }

        var tag = Guid.NewGuid().ToString("N")[..8];
        var near = new User { ExternalSubject = $"near-{tag}@partner.test", DisplayName = "Near Patil", FirstName = "Near", OrganizationId = organization, StoreId = world.Store.Id, Role = Role.DeliveryPartner, IsActive = true };
        var far = new User { ExternalSubject = $"far-{tag}@partner.test", DisplayName = "Far Patil", FirstName = "Far", OrganizationId = organization, StoreId = world.Store.Id, Role = Role.DeliveryPartner, IsActive = true };
        var order = new Order { OrderNumber = $"DSP-{tag}", UserId = customerUser, StoreId = world.Store.Id, DeliveryAddress = "Flat 1", TotalAmount = 100, Status = OrderStatus.Ready, Latitude = 41.02, Longitude = 41.0, Items = [] };
        await using (var db = world.Db())
        {
            db.Users.AddRange(near, far);
            db.Orders.Add(order);
            await db.SaveChangesAsync();
        }

        try
        {
            // The database is shared with the other SQL tests: leave only this test's order waiting, so it is the one offered.
            await using (var db = world.Db())
            {
                await db.DeliveryOffers.ExecuteDeleteAsync();
                await db.Orders.Where(item => item.Status == OrderStatus.Ready && item.DeliveryPartnerId == null && item.Id != order.Id).ExecuteUpdateAsync(set => set.SetProperty(item => item.Status, OrderStatus.Cancelled));
            }

            await using (var db = world.Db())
            {
                Assert.Equal(DispatchStatus.Succeeded, (await As(db, organization, Guid.NewGuid(), Role.Admin).SaveSettingsAsync(new SaveDispatchSettingsRequest(true, 10, 10, 60, 3))).Status);
            }

            foreach (var (partner, latitude) in new[] { (near, 41.005), (far, 41.03) })
            {
                await using var db = world.Db();
                Assert.True((await As(db, organization, partner.Id, Role.DeliveryPartner).SetDutyAsync(new DutyRequest(true, latitude, 41.0))).Value!.OnDuty);
            }

            await using (var db = world.Db())
            {
                await As(db, organization, Guid.NewGuid(), Role.Admin).RunAsync();
            }

            await using (var db = world.Db())
            {
                var offers = await db.DeliveryOffers.AsNoTracking().Where(offer => offer.OrderId == order.Id).ToListAsync();
                var only = Assert.Single(offers);
                Assert.Equal((near.Id, OfferOutcomes.Pending), (only.PartnerId, only.Outcome));
                Assert.InRange(only.PartnerToStoreKm, 0.5, 0.6);
                Assert.InRange(only.StoreToCustomerKm, 2.1, 2.3);
                var seen = (await As(db, organization, near.Id, Role.DeliveryPartner).MyOffersAsync()).Value!.Single(item => item.OrderId == order.Id);
                Assert.Equal(("Store " + world.Store.Name.Replace("Store ", ""), 100m), (seen.StoreName, seen.CashToCollect));
                Assert.DoesNotContain((await As(db, organization, far.Id, Role.DeliveryPartner).MyOffersAsync()).Value!, item => item.OrderId == order.Id);
            }

            // A second offer for the same order, so two partners can race for it: exactly one wins.
            Guid nearOffer, farOffer;
            await using (var db = world.Db())
            {
                nearOffer = (await db.DeliveryOffers.AsNoTracking().SingleAsync(offer => offer.OrderId == order.Id)).Id;
                var second = new DeliveryOffer { OrderId = order.Id, PartnerId = far.Id, SentAt = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow.AddSeconds(60) };
                db.DeliveryOffers.Add(second);
                await db.SaveChangesAsync();
                farOffer = second.Id;
            }

            var results = await Task.WhenAll(
                Task.Run(async () => { await using var db = world.Db(); return await As(db, organization, near.Id, Role.DeliveryPartner).AcceptAsync(nearOffer); }),
                Task.Run(async () => { await using var db = world.Db(); return await As(db, organization, far.Id, Role.DeliveryPartner).AcceptAsync(farOffer); }));
            Assert.Single(results, result => result.Status == DispatchStatus.Succeeded);
            Assert.Single(results, result => result.Status == DispatchStatus.Gone);

            await using (var db = world.Db())
            {
                var saved = await db.Orders.AsNoTracking().SingleAsync(item => item.Id == order.Id);
                Assert.NotNull(saved.DeliveryPartnerId);
                Assert.Equal(4, saved.DeliveryOtp!.Length);
                var winner = results[0].Status == DispatchStatus.Succeeded ? near.Id : far.Id;
                Assert.Equal(winner, saved.DeliveryPartnerId);

                await As(db, organization, Guid.NewGuid(), Role.Admin).RunAsync();
                var outcomes = await db.DeliveryOffers.AsNoTracking().Where(offer => offer.OrderId == order.Id).Select(offer => offer.Outcome).ToListAsync();
                Assert.Contains(OfferOutcomes.Accepted, outcomes);
                Assert.DoesNotContain(OfferOutcomes.Pending, outcomes);
            }
        }
        finally
        {
            await using var db = world.Db();
            await db.DeliveryOffers.Where(offer => offer.OrderId == order.Id).ExecuteDeleteAsync();
            await db.Orders.Where(item => item.Id == order.Id).ExecuteUpdateAsync(set => set.SetProperty(item => item.Status, OrderStatus.Cancelled));
            await db.PartnerDuties.Where(duty => duty.PartnerId == near.Id || duty.PartnerId == far.Id).ExecuteDeleteAsync();
            await db.DispatchSettings.ExecuteDeleteAsync();
        }
    }
}
