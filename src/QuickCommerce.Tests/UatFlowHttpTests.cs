using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QuickCommerce.Domain;
using Xunit;

namespace QuickCommerce.Tests;

/// <summary>
/// The paths testers are likely to try that are not the happy one, from checkout to the end, over HTTP (opt-in, disposable database):
/// the store cancels an accepted order, a delivery fails, and a customer reports a problem.
/// </summary>
[Collection("SqlServer")]
public sealed class UatFlowHttpTests : IClassFixture<ApiHarness>
{
    private readonly ApiHarness api;

    public UatFlowHttpTests(ApiHarness api) => this.api = api;

    [Fact]
    public async Task An_accepted_order_can_be_cancelled_by_the_store_only_and_the_stock_returns()
    {
        if (ApiHarness.ConnectionString is null) { return; }
        await using var shop = await Shop.OpenAsync(api);
        var id = await shop.PlaceAsync();
        await shop.StatusAsync(id, OrderStatus.Accepted);

        using var late = await shop.Customer.PostAsync($"/api/customer/orders/{id}/cancel", null);
        Assert.Equal(HttpStatusCode.Conflict, late.StatusCode);

        await Ok(shop.Manager.PostAsJsonAsync($"/api/operations/orders/{id}/cancel", new { reason = "CustomerRequest" }));

        Assert.Equal(OrderStatus.Cancelled, await shop.StatusOfAsync(id));
        Assert.Equal(5, await shop.World.Stock());
    }

    [Fact]
    public async Task A_failed_delivery_can_be_closed_by_the_store_and_the_stock_returns()
    {
        if (ApiHarness.ConnectionString is null) { return; }
        await using var shop = await Shop.OpenAsync(api);
        var id = await shop.PlaceAsync();
        await shop.SendOutAsync(id);

        await Ok(shop.Partner.PostAsJsonAsync($"/api/delivery/{id}/failed", new { reason = "CustomerUnavailable" }));
        await Ok(shop.Manager.PostAsJsonAsync($"/api/operations/orders/{id}/cancel", new { reason = "DeliveryFailed" }));

        Assert.Equal(OrderStatus.Cancelled, await shop.StatusOfAsync(id));
        Assert.Equal(5, await shop.World.Stock());
    }

    [Fact]
    public async Task A_delivered_order_can_be_reported_and_the_manager_decides_once()
    {
        if (ApiHarness.ConnectionString is null) { return; }
        await using var shop = await Shop.OpenAsync(api);
        var id = await shop.PlaceAsync();
        await shop.SendOutAsync(id);

        var order = await Ok(shop.Customer.GetAsync($"/api/customer/orders/{id}"));
        await Ok(shop.Partner.PostAsJsonAsync($"/api/delivery/{id}/deliver", new { otp = order.GetProperty("deliveryOtp").GetString(), cashCollected = order.GetProperty("totalAmount").GetDecimal() }));

        var report = new { kind = "Damaged", items = new[] { new { productId = shop.World.Product.Id, variantId = shop.World.Kilo.Id, quantity = 1 } }, note = "Squashed" };
        var issueId = (await Ok(shop.Customer.PostAsJsonAsync($"/api/customer/orders/{id}/issue", report))).GetProperty("id").GetGuid();

        await Ok(shop.Manager.PostAsJsonAsync($"/api/issues/{issueId}/decide", new { approve = true }));
        using var again = await shop.Manager.PostAsJsonAsync($"/api/issues/{issueId}/decide", new { approve = true });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        await Ok(shop.Manager.PostAsync($"/api/issues/{issueId}/cash-paid", null));
    }

    private static async Task<JsonElement> Ok(Task<HttpResponseMessage> send)
    {
        using var response = await send;
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode} {response.RequestMessage!.RequestUri!.AbsolutePath}: {body}");
        using var json = JsonDocument.Parse(body);
        return json.RootElement.GetProperty("data").Clone();
    }

    /// <summary>A new store with one product (5 in stock), a customer with it in the cart, a store manager and a delivery partner.</summary>
    private sealed class Shop : IAsyncDisposable
    {
        public required CheckoutEfIntegrationTests.World World { get; init; }
        public required HttpClient Customer { get; init; }
        public required HttpClient Manager { get; init; }
        public required HttpClient Partner { get; init; }
        private Guid partnerId;

        public static async Task<Shop> OpenAsync(ApiHarness api)
        {
            await api.PrepareAsync();
            var world = await CheckoutEfIntegrationTests.World.CreateAsync(customers: 1, stock: 5);
            using var admin = await api.ClientAsync(ApiHarness.Admin);
            await using var db = world.Db();
            var organizationId = (await db.Stores.AsNoTracking().SingleAsync(store => store.Id == world.Store.Id)).OrganizationId;
            // Made the way an administrator makes them, so they get the same role records as real staff.
            async Task<Guid> MemberAsync(string name, string role, string? category) =>
                (await Ok(admin.PostAsJsonAsync("/api/users", new { firstName = name, lastName = "Test", email = $"{world.Token}-{name}@example.test", organizationId, storeId = world.Store.Id, role, staffCategory = category, isActive = true }))).GetProperty("id").GetGuid();
            var managerId = await MemberAsync("manager", "StoreStaff", "StoreManager");
            var partnerId = await MemberAsync("partner", "DeliveryPartner", null);
            var customerId = await db.Users.Where(user => user.ExternalSubject == world.Emails[0]).Select(user => user.Id).SingleAsync();

            return new Shop
            {
                World = world,
                Customer = await api.ClientAsync(customerId),
                Manager = await api.ClientAsync(managerId),
                Partner = await api.ClientAsync(partnerId),
                partnerId = partnerId,
            };
        }

        public async Task<Guid> PlaceAsync() =>
            (await Ok(Customer.PostAsJsonAsync($"/api/checkout/{World.Store.Id}", new { deliveryAddress = "Flat 4, Test Street", latitude = 41.0, longitude = 41.0 }))).GetProperty("id").GetGuid();

        public Task StatusAsync(Guid orderId, OrderStatus status) => Ok(Manager.PostAsJsonAsync($"/api/operations/orders/{orderId}/status", new { status }));

        public async Task SendOutAsync(Guid orderId)
        {
            await StatusAsync(orderId, OrderStatus.Accepted);
            await StatusAsync(orderId, OrderStatus.Preparing);
            await StatusAsync(orderId, OrderStatus.Ready);
            await Ok(Manager.PostAsJsonAsync($"/api/operations/orders/{orderId}/assign", new { partnerId }));
            await Ok(Partner.PostAsync($"/api/delivery/{orderId}/pickup", null));
        }

        public async Task<OrderStatus> StatusOfAsync(Guid orderId)
        {
            await using var db = World.Db();
            return (await db.Orders.AsNoTracking().SingleAsync(order => order.Id == orderId)).Status;
        }

        // The database is disposable, so the orders and people made here stay in it.
        public ValueTask DisposeAsync()
        {
            Customer.Dispose();
            Manager.Dispose();
            Partner.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
