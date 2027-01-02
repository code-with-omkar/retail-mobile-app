using Microsoft.EntityFrameworkCore;
using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Application.Services;
using QuickCommerce.Domain;
using QuickCommerce.Infrastructure.Persistence;
using Xunit;
using static QuickCommerce.Tests.CheckoutEfIntegrationTests;

namespace QuickCommerce.Tests;

/// <summary>Refer a friend against a real SQL Server (opt-in, like the other SQL tests): the code, the friend's coupon, the referrer's reward and who may use what.</summary>
[Collection("SqlServer")]
public sealed class ReferralEfTests
{
    private sealed class Who(UserContext? context) : ICurrentUserContextResolver
    {
        public Task<UserContext?> ResolveAsync(CancellationToken cancellationToken = default) => Task.FromResult(context);
    }

    private sealed class Admin(Guid organizationId) : IAuthorizationScopeService
    {
        private AuthorizationScope Scope => new(Guid.NewGuid(), organizationId, new HashSet<string> { "ApplicationAdmin" }, new HashSet<Guid>(), new HashSet<string>());
        public Task<AuthorizationScope?> ResolveAsync(CancellationToken cancellationToken = default) => Task.FromResult<AuthorizationScope?>(Scope);
        public Task<AuthorizationScope?> ResolveForUserAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<AuthorizationScope?>(Scope);
        public Task<bool> HasPermissionAsync(string permissionCode, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<bool> CanAccessStoreAsync(Guid storeId, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<bool> OwnsCustomerAsync(Guid customerId, CancellationToken cancellationToken = default) => Task.FromResult(false);
    }

    private sealed class Nobody : IAuthorizationScopeService
    {
        public Task<AuthorizationScope?> ResolveAsync(CancellationToken cancellationToken = default) => Task.FromResult<AuthorizationScope?>(null);
        public Task<AuthorizationScope?> ResolveForUserAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<AuthorizationScope?>(null);
        public Task<bool> HasPermissionAsync(string permissionCode, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> CanAccessStoreAsync(Guid storeId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> OwnsCustomerAsync(Guid customerId, CancellationToken cancellationToken = default) => Task.FromResult(false);
    }

    private sealed record Person(Guid UserId, Guid OrganizationId);

    private static async Task<Person> PersonOf(World world, int index)
    {
        await using var db = world.Db();
        var userId = await db.Customers.Where(customer => customer.Id == world.CustomerIds[index]).Select(customer => customer.UserId).SingleAsync();
        return new Person(userId, await db.Stores.Where(store => store.Id == world.Store.Id).Select(store => store.OrganizationId).SingleAsync());
    }

    private static ReferralService As(QuickCommerceDbContext db, Person person) =>
        new(new EfReferralStore(db), new EfCouponStore(db), new Admin(person.OrganizationId), new Who(new UserContext(person.UserId, person.OrganizationId, null, Role.Customer)));

    private static async Task Switch(World world, Person any, ReferralSettingsDto settings)
    {
        await using var db = world.Db();
        var admin = new ReferralService(new EfReferralStore(db), new EfCouponStore(db), new Admin(any.OrganizationId), new Who(null));
        Assert.Equal(ReferralStatus.Succeeded, (await admin.SaveSettingsAsync(settings)).Status);
    }

    private static async Task SwitchOff(World world, Person any)
    {
        await using var db = world.Db();
        await db.ReferralSettings.Where(row => row.OrganizationId == any.OrganizationId).ExecuteDeleteAsync();
    }

    private static readonly ReferralSettingsDto On = new(true, 20, 30, 0, 30);

    [Fact]
    public async Task Referrals_are_off_until_an_administrator_sets_them_and_a_customer_cannot_change_the_settings()
    {
        if (ConnectionString is null) { return; }
        await using var world = await World.CreateAsync(1, 10);
        var me = await PersonOf(world, 0);
        await SwitchOff(world, me);
        try
        {
            await using var db = world.Db();
            var summary = (await As(db, me).MineAsync()).Value!;
            Assert.False(summary.Settings.IsEnabled);
            Assert.Null(summary.Code);
            Assert.False(summary.CanEnterCode);

            var asCustomer = new ReferralService(new EfReferralStore(db), new EfCouponStore(db), new Nobody(), new Who(new UserContext(me.UserId, me.OrganizationId, null, Role.Customer)));
            Assert.Equal(ReferralStatus.Forbidden, (await asCustomer.SaveSettingsAsync(On)).Status);

            var admin = new ReferralService(new EfReferralStore(db), new EfCouponStore(db), new Admin(me.OrganizationId), new Who(null));
            Assert.Equal(ReferralStatus.Invalid, (await admin.SaveSettingsAsync(On with { ValidDays = 0 })).Status);
            Assert.Equal(ReferralStatus.Invalid, (await admin.SaveSettingsAsync(On with { FriendAmount = 0, ReferrerAmount = 0 })).Status);
            Assert.Equal(ReferralStatus.Succeeded, (await admin.SaveSettingsAsync(On)).Status);
            Assert.Equal(On, (await admin.GetSettingsAsync()).Value);
        }
        finally
        {
            await SwitchOff(world, me);
        }
    }

    [Fact]
    public async Task A_customer_gets_one_code_for_good_and_a_friend_who_enters_it_gets_a_personal_coupon_only_they_can_use()
    {
        if (ConnectionString is null) { return; }
        await using var world = await World.CreateAsync(3, 10);
        var referrer = await PersonOf(world, 0);
        var friend = await PersonOf(world, 1);
        var stranger = await PersonOf(world, 2);
        await Switch(world, referrer, On);
        try
        {
            string code;
            await using (var db = world.Db())
            {
                var first = (await As(db, referrer).MineAsync()).Value!;
                code = first.Code!;
                Assert.StartsWith("QC", code);
                Assert.Equal(code, (await As(db, referrer).MineAsync()).Value!.Code);
                Assert.Equal(ReferralStatus.Invalid, (await As(db, referrer).ApplyAsync(code)).Status); // not their own
                Assert.Equal(ReferralStatus.NotFound, (await As(db, friend).ApplyAsync("NOPE12")).Status);
            }

            string couponCode;
            await using (var db = world.Db())
            {
                var applied = await As(db, friend).ApplyAsync(code.ToLowerInvariant());
                Assert.Equal(ReferralStatus.Succeeded, applied.Status);
                Assert.Equal(20m, applied.Value!.Amount);
                couponCode = applied.Value.CouponCode;
                Assert.Equal(ReferralStatus.Conflict, (await As(db, friend).ApplyAsync(code)).Status); // only once
                var mine = (await As(db, friend).MineAsync()).Value!;
                Assert.False(mine.CanEnterCode);
                Assert.Equal(couponCode, Assert.Single(mine.Coupons).Code);
                Assert.Equal("Welcome", mine.Coupons[0].Reason);
            }

            // The coupon is the friend's alone: anyone else is told the code does not exist, and the administrator's list does not carry it.
            await using (var db = world.Db())
            {
                var coupon = await new EfCouponStore(db).GetByCodeAsync(friend.OrganizationId, couponCode);
                var asFriend = CouponRules.Check(coupon, new CouponContext(100, 25, DateTime.UtcNow, 0, 0, false, friend.UserId));
                var asStranger = CouponRules.Check(coupon, new CouponContext(100, 25, DateTime.UtcNow, 0, 0, false, stranger.UserId));
                Assert.Equal(CouponCheck.Valid, asFriend.Check);
                Assert.Equal(20m, asFriend.Discount);
                Assert.Equal(CouponCheck.NotFound, asStranger.Check);
                Assert.DoesNotContain(await new EfCouponStore(db).ListAsync(friend.OrganizationId), item => item.Coupon.Code == couponCode);
            }

            // At checkout the friend gets it and the stranger is refused.
            var friendOrder = await world.Checkout(world.CustomerIds[1], Commit("k" + Guid.NewGuid().ToString("N")[..12]) with { CouponCode = couponCode });
            Assert.Equal(CheckoutCommitStatus.Succeeded, friendOrder.Status);
            Assert.Equal(20m, friendOrder.Order!.CouponDiscount);
            var strangerOrder = await world.Checkout(world.CustomerIds[2], Commit("k" + Guid.NewGuid().ToString("N")[..12]) with { CouponCode = couponCode });
            Assert.Equal(CheckoutCommitStatus.CouponRejected, strangerOrder.Status);
        }
        finally
        {
            await SwitchOff(world, referrer);
        }
    }

    [Fact]
    public async Task A_friend_who_has_already_ordered_cannot_enter_a_code()
    {
        if (ConnectionString is null) { return; }
        await using var world = await World.CreateAsync(2, 10);
        var referrer = await PersonOf(world, 0);
        var friend = await PersonOf(world, 1);
        await Switch(world, referrer, On);
        try
        {
            await using var db = world.Db();
            var code = (await As(db, referrer).MineAsync()).Value!.Code!;
            Assert.Equal(CheckoutCommitStatus.Succeeded, (await world.Checkout(world.CustomerIds[1], Commit("k" + Guid.NewGuid().ToString("N")[..12]))).Status);

            Assert.False((await As(db, friend).MineAsync()).Value!.CanEnterCode);
            var result = await As(db, friend).ApplyAsync(code);
            Assert.Equal(ReferralStatus.Invalid, result.Status);
        }
        finally
        {
            await SwitchOff(world, referrer);
        }
    }

    [Fact]
    public async Task The_referrer_is_rewarded_once_when_the_friends_first_order_is_delivered_and_not_when_referrals_are_off()
    {
        if (ConnectionString is null) { return; }
        await using var world = await World.CreateAsync(2, 10);
        var referrer = await PersonOf(world, 0);
        var friend = await PersonOf(world, 1);
        await Switch(world, referrer, On with { MinOrder = 100 });
        try
        {
            await using var db = world.Db();
            var code = (await As(db, referrer).MineAsync()).Value!.Code!;
            Assert.Equal(ReferralStatus.Succeeded, (await As(db, friend).ApplyAsync(code)).Status);
            Assert.Empty((await As(db, referrer).MineAsync()).Value!.Coupons);

            // Nothing for a customer nobody brought in.
            await As(db, referrer).OrderDeliveredAsync(referrer.UserId);
            Assert.Empty((await As(db, referrer).MineAsync()).Value!.Coupons);

            // Switched off: the reward waits.
            await Switch(world, referrer, On with { IsEnabled = false });
            await As(db, friend).OrderDeliveredAsync(friend.UserId);
            Assert.Empty((await As(db, referrer).MineAsync()).Value!.Coupons);
            await Switch(world, referrer, On with { MinOrder = 100 });

            // Delivered twice, rewarded once.
            await Task.WhenAll(Enumerable.Range(0, 3).Select(async _ =>
            {
                await using var other = world.Db();
                await As(other, friend).OrderDeliveredAsync(friend.UserId);
            }));
            await As(db, friend).OrderDeliveredAsync(friend.UserId);

            var summary = (await As(db, referrer).MineAsync()).Value!;
            var reward = Assert.Single(summary.Coupons);
            Assert.Equal(30m, reward.Amount);
            Assert.Equal(100m, reward.MinOrder);
            Assert.Equal("Friend", reward.Reason);
            Assert.Equal("Available", reward.Status);
            Assert.Equal(1, summary.Invited);
            Assert.Equal(1, summary.Rewarded);
        }
        finally
        {
            await SwitchOff(world, referrer);
        }
    }
}
