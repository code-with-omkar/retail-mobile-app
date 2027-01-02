using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Application.Services;
using QuickCommerce.Domain;
using QuickCommerce.Infrastructure.Persistence;
using Xunit;

namespace QuickCommerce.Tests;

/// <summary>Push messages: registering phones, writing messages in the phone's language, and sending each notification once.</summary>
public sealed class PushTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 6, 0, 0, DateTimeKind.Utc);

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(Now);
    }

    private sealed class Who(UserContext? context) : ICurrentUserContextResolver
    {
        public Task<UserContext?> ResolveAsync(CancellationToken cancellationToken = default) => Task.FromResult(context);
    }

    private sealed class FakeStore : IPushStore
    {
        public List<DeviceToken> Devices { get; } = [];
        public List<PendingPush> Waiting { get; } = [];
        public List<Guid> Released { get; } = [];
        public List<string> Removed { get; } = [];
        public DateTime? Since { get; private set; }

        public Task SaveDeviceAsync(Guid userId, string token, string app, string language, DateTime now, int keep, CancellationToken cancellationToken = default)
        {
            Devices.RemoveAll(device => device.Token == token);
            Devices.Add(new DeviceToken { UserId = userId, Token = token, App = app, Language = language });
            return Task.CompletedTask;
        }

        public Task RemoveDeviceAsync(Guid userId, string token, CancellationToken cancellationToken = default)
        {
            Devices.RemoveAll(device => device.UserId == userId && device.Token == token);
            return Task.CompletedTask;
        }

        public Task RemoveDeadAsync(IReadOnlyCollection<string> tokens, CancellationToken cancellationToken = default)
        {
            Removed.AddRange(tokens);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<DeviceToken>> DevicesAsync(Guid userId, string app, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DeviceToken>>(Devices.Where(device => device.UserId == userId && device.App == app).ToArray());

        public Task<IReadOnlyList<PendingPush>> ClaimAsync(DateTime since, DateTime now, int take, CancellationToken cancellationToken = default)
        {
            Since = since;
            var taken = Waiting.ToArray();
            Waiting.Clear();
            return Task.FromResult<IReadOnlyList<PendingPush>>(taken);
        }

        public Task ReleaseAsync(Guid notificationId, CancellationToken cancellationToken = default)
        {
            Released.Add(notificationId);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeSender : IPushSender
    {
        public List<(string[] Tokens, PushMessage Message)> Sent { get; } = [];
        public string? Dead { get; set; }
        public bool Down { get; set; }

        public Task<IReadOnlyList<string>> SendAsync(IReadOnlyList<string> tokens, PushMessage message, CancellationToken cancellationToken = default)
        {
            if (Down) throw new InvalidOperationException("down");
            Sent.Add((tokens.ToArray(), message));
            return Task.FromResult<IReadOnlyList<string>>(tokens.Where(token => token == Dead).ToArray());
        }
    }

    [Theory]
    [InlineData("off", false, null)]
    [InlineData("Off", true, null)]
    [InlineData("Log", false, null)]
    [InlineData("Log", true, "development only")]
    [InlineData("Sometimes", false, "Off, Log or Firebase")]
    [InlineData("Firebase", false, "KeyFile")]
    public void Settings_are_off_by_default_and_unsafe_ones_are_refused(string mode, bool production, string? problem)
    {
        Assert.False(new PushSettings().IsOn);
        var settings = new PushSettings { Mode = mode };

        var error = Record.Exception(() => settings.Validate(production));

        if (problem is null) Assert.Null(error);
        else Assert.Contains(problem, Assert.IsType<InvalidOperationException>(error).Message);
    }

    [Theory]
    [InlineData(Role.Customer, "Customer", DeviceStatus.Succeeded)]
    [InlineData(Role.DeliveryPartner, "delivery", DeviceStatus.Succeeded)]
    [InlineData(Role.Customer, "Delivery", DeviceStatus.Forbidden)]
    [InlineData(Role.DeliveryPartner, "Customer", DeviceStatus.Forbidden)]
    [InlineData(Role.StoreStaff, "Customer", DeviceStatus.Forbidden)]
    public async Task A_phone_is_registered_only_for_the_app_the_account_uses(Role role, string app, DeviceStatus expected)
    {
        var store = new FakeStore();
        var service = new DeviceService(store, new Who(new UserContext(Guid.NewGuid(), Guid.NewGuid(), null, role)), new Clock());

        Assert.Equal(expected, (await service.RegisterAsync(new RegisterDeviceRequest("  abc ", app, "MR"))).Status);

        if (expected == DeviceStatus.Succeeded) Assert.Equal(("abc", "mr"), (store.Devices.Single().Token, store.Devices.Single().Language));
        else Assert.Empty(store.Devices);
    }

    [Fact]
    public async Task Nobody_signed_in_or_a_bad_address_registers_nothing()
    {
        var store = new FakeStore();
        var anonymous = new DeviceService(store, new Who(null), new Clock());
        var customer = new DeviceService(store, new Who(new UserContext(Guid.NewGuid(), Guid.NewGuid(), null, Role.Customer)), new Clock());

        Assert.Equal(DeviceStatus.Forbidden, (await anonymous.RegisterAsync(new RegisterDeviceRequest("abc", "Customer"))).Status);
        Assert.Equal(DeviceStatus.Forbidden, (await anonymous.RemoveAsync(new RemoveDeviceRequest("abc"))).Status);
        foreach (var bad in new[] { null, "  ", new string('x', DeviceService.MaxTokenLength + 1) })
        {
            Assert.Equal(DeviceStatus.Invalid, (await customer.RegisterAsync(new RegisterDeviceRequest(bad, "Customer"))).Status);
        }

        Assert.Empty(store.Devices);
    }

    [Fact]
    public async Task A_notification_goes_to_each_phone_in_its_language_and_dead_addresses_are_dropped()
    {
        var (store, sender, user) = (new FakeStore(), new FakeSender { Dead = "old" }, Guid.NewGuid());
        foreach (var (token, language) in new[] { ("en1", "en"), ("mr1", "mr"), ("old", "en") })
        {
            await store.SaveDeviceAsync(user, token, DeviceApps.Customer, language, Now, 5);
        }

        await store.SaveDeviceAsync(user, "partner", DeviceApps.Delivery, "en", Now, 5);
        var note = NotificationCatalog.Create(Guid.NewGuid(), Guid.NewGuid(), NotificationTypes.OrderDelivered, "KHG-1");
        store.Waiting.Add(new PendingPush(note, user));
        var settings = new PushSettings { MaxAgeMinutes = 20 };

        var (sent, failure) = await new PushDispatcher(store, sender, settings, new Clock()).SendWaitingAsync();

        Assert.Equal((1, null), (sent, failure));
        Assert.Equal(Now.AddMinutes(-20), store.Since);
        var english = sender.Sent.Single(item => item.Tokens.Contains("en1"));
        Assert.Equal("Order delivered", english.Message.Title);
        Assert.DoesNotContain("KHG-1", english.Message.Body);
        Assert.Equal(note.OrderId.ToString(), english.Message.Data["orderId"]);
        Assert.Equal("ऑर्डर पोहोचली", sender.Sent.Single(item => item.Tokens.Contains("mr1")).Message.Title);
        Assert.DoesNotContain(sender.Sent, item => item.Tokens.Contains("partner"));
        Assert.Equal(["old"], store.Removed);
    }

    [Fact]
    public async Task An_offer_push_carries_its_picture_and_opens_the_offer()
    {
        var (store, sender, user) = (new FakeStore(), new FakeSender(), Guid.NewGuid());
        await store.SaveDeviceAsync(user, "en1", DeviceApps.Customer, "en", Now, 5);
        var offer = new Campaign { Id = Guid.NewGuid(), TitleEn = "Diwali sale", BodyEn = "Sweets for less.", ImageUrl = "/media/offers/d.jpg" };
        var note = new Notification { CustomerId = Guid.NewGuid(), Type = NotificationTypes.Offer, Category = NotificationCategories.Offer, Title = offer.TitleEn, Message = offer.BodyEn!, CampaignId = offer.Id, Campaign = offer };
        store.Waiting.Add(new PendingPush(note, user));

        await new PushDispatcher(store, sender, new PushSettings { ImageBaseUrl = "https://api.example.com/" }, new Clock()).SendWaitingAsync();
        var message = sender.Sent.Single().Message;
        Assert.Equal("https://api.example.com/media/offers/d.jpg", message.ImageUrl);
        Assert.Equal(offer.Id.ToString(), message.Data["offerId"]);

        // With no public address set, the picture is left out rather than sent as a link no phone can open.
        sender.Sent.Clear();
        store.Waiting.Add(new PendingPush(note, user));
        await new PushDispatcher(store, sender, new PushSettings(), new Clock()).SendWaitingAsync();
        Assert.Null(sender.Sent.Single().Message.ImageUrl);
    }

    [Fact]
    public async Task One_that_cannot_be_sent_is_put_back_and_one_without_a_phone_is_simply_done()
    {
        var (store, sender, user) = (new FakeStore(), new FakeSender { Down = true }, Guid.NewGuid());
        await store.SaveDeviceAsync(user, "en1", DeviceApps.Customer, "en", Now, 5);
        var stuck = NotificationCatalog.Create(Guid.NewGuid(), Guid.NewGuid(), NotificationTypes.OrderPlaced, "KHG-2");
        var nobody = NotificationCatalog.Create(Guid.NewGuid(), Guid.NewGuid(), NotificationTypes.OrderPlaced, "KHG-3");
        store.Waiting.AddRange([new PendingPush(stuck, user), new PendingPush(nobody, Guid.NewGuid())]);

        var (sent, failure) = await new PushDispatcher(store, sender, new PushSettings(), new Clock()).SendWaitingAsync();

        Assert.Equal(0, sent);
        Assert.NotNull(failure);
        Assert.Equal([stuck.Id], store.Released);
    }

    [Fact]
    public async Task A_delivery_alert_reaches_the_partners_delivery_app_only()
    {
        var (store, sender, partner) = (new FakeStore(), new FakeSender(), Guid.NewGuid());
        await store.SaveDeviceAsync(partner, "d1", DeviceApps.Delivery, "en", Now, 5);
        await store.SaveDeviceAsync(partner, "c1", DeviceApps.Customer, "en", Now, 5);

        Assert.True(await new PushDispatcher(store, sender, new PushSettings(), new Clock()).DeliveryAssignedAsync(partner, Guid.NewGuid(), "KHG-4"));

        var only = sender.Sent.Single();
        Assert.Equal(["d1"], only.Tokens);
        Assert.Equal("Delivery", only.Message.Data["kind"]);
        Assert.DoesNotContain("KHG-4", only.Message.Body); // the order number is not shown
        Assert.Contains("new order", only.Message.Body);
    }
}

[Collection("SqlServer")]
public sealed class PushEfIntegrationTests(ApiHarness api) : IClassFixture<ApiHarness>
{
    [Fact]
    public async Task The_api_keeps_one_owner_per_phone_and_removes_only_your_own()
    {
        if (ApiHarness.ConnectionString is null) return;
        var customer = await api.ClientAsync(ApiHarness.Customer);
        var partner = await api.ClientAsync(ApiHarness.DeliveryPartner);
        var token = "test-" + Guid.NewGuid().ToString("N");
        async Task<List<DeviceToken>> RowsAsync()
        {
            using var scope = api.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<QuickCommerceDbContext>().DeviceTokens.AsNoTracking().Where(item => item.Token == token).ToListAsync();
        }

        try
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await (await api.ClientAsync(null)).PutAsJsonAsync("api/devices", new RegisterDeviceRequest(token, "Customer"))).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await customer.PutAsJsonAsync("api/devices", new RegisterDeviceRequest(token, "Customer", "mr"))).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await customer.PutAsJsonAsync("api/devices", new RegisterDeviceRequest(token, "Customer", "en"))).StatusCode);
            Assert.Equal((ApiHarness.Customer, "en"), (await RowsAsync()).Select(item => (item.UserId, item.Language)).Single());

            // The phone changes hands: the new owner gets it, and the earlier one cannot remove it.
            Assert.Equal(HttpStatusCode.OK, (await partner.PutAsJsonAsync("api/devices", new RegisterDeviceRequest(token, "Delivery"))).StatusCode);
            Assert.Equal(ApiHarness.DeliveryPartner, (await RowsAsync()).Single().UserId);
            Assert.Equal(HttpStatusCode.OK, (await customer.PostAsJsonAsync("api/devices/remove", new RemoveDeviceRequest(token))).StatusCode);
            Assert.Single(await RowsAsync());
            Assert.Equal(HttpStatusCode.OK, (await partner.PostAsJsonAsync("api/devices/remove", new RemoveDeviceRequest(token))).StatusCode);
            Assert.Empty(await RowsAsync());
        }
        finally
        {
            using var scope = api.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<QuickCommerceDbContext>().DeviceTokens.Where(item => item.Token == token).ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task Only_the_newest_phones_are_kept_and_a_notification_is_taken_once()
    {
        if (ApiHarness.ConnectionString is null) return;
        await api.PrepareAsync();
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuickCommerceDbContext>();
        var store = new EfPushStore(db);
        var prefix = "keep-" + Guid.NewGuid().ToString("N");
        // Far in the future, so no other test's notification is in the window.
        var day = new DateTime(2090, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var customerId = await db.Customers.Where(item => item.UserId == ApiHarness.Customer).Select(item => item.Id).SingleAsync();
        var note = new Notification { CustomerId = customerId, Type = "Test", Title = "t", Message = "m", CreatedAt = day.AddMinutes(1) };
        try
        {
            for (var i = 0; i < 4; i++)
            {
                await store.SaveDeviceAsync(ApiHarness.Customer, prefix + i, DeviceApps.Customer, "en", day.AddMinutes(i), 2);
            }

            Assert.Equal([prefix + "2", prefix + "3"], (await store.DevicesAsync(ApiHarness.Customer, DeviceApps.Customer)).Select(item => item.Token).Order());
            await store.RemoveDeadAsync([prefix + "2"]);
            Assert.Single(await store.DevicesAsync(ApiHarness.Customer, DeviceApps.Customer));

            db.Notifications.Add(note);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();

            var first = await store.ClaimAsync(day, day.AddMinutes(2), 10);
            Assert.Equal((note.Id, ApiHarness.Customer), first.Select(item => (item.Notification.Id, item.UserId)).Single());
            Assert.Empty(await store.ClaimAsync(day, day.AddMinutes(3), 10));
            await store.ReleaseAsync(note.Id);
            Assert.Single(await store.ClaimAsync(day, day.AddMinutes(4), 10));
        }
        finally
        {
            await db.DeviceTokens.Where(item => item.Token.StartsWith(prefix)).ExecuteDeleteAsync();
            await db.Notifications.Where(item => item.Id == note.Id).ExecuteDeleteAsync();
        }
    }
}
