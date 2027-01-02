using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using QuickCommerce.Application.Interfaces;
using Xunit;

namespace QuickCommerce.Tests;

/// <summary>
/// The platform administrator and store order actions over HTTP, with the setting off and on (opt-in, disposable database). The seeded
/// administrator is recorded as the older "Admin" and signs in with the ApplicationAdmin role, as the demo one does.
/// </summary>
[Collection("SqlServer")]
public sealed class PlatformAdminOrderHttpTests : IClassFixture<ApiHarness>
{
    private readonly ApiHarness api;

    public PlatformAdminOrderHttpTests(ApiHarness api) => this.api = api;

    [Theory]
    [InlineData("false", false)]
    [InlineData("true", true)]
    public async Task Order_actions_and_the_portal_buttons_follow_the_setting(string setting, bool allowed)
    {
        if (ApiHarness.ConnectionString is null) { return; }
        await api.PrepareAsync();
        using var server = api.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["Orders:PlatformAdminCanOperate"] = setting })));
        using var client = server.CreateClient();
        using (var scope = server.Services.CreateScope())
        {
            var session = await scope.ServiceProvider.GetRequiredService<ISessionIssuer>().IssueAsync(ApiHarness.Admin, "127.0.0.1");
            client.DefaultRequestHeaders.Authorization = new("Bearer", session.Response!.AccessToken);
        }

        using var list = await client.GetAsync("/api/orders/paged");
        using var accept = await client.PostAsJsonAsync($"/api/operations/orders/{Guid.NewGuid()}/status", new { status = 1 });
        using var partners = await client.GetAsync($"/api/delivery/partners?storeId={Guid.NewGuid()}");

        Assert.Equal(allowed, JsonDocument.Parse(await list.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("canOperate").GetBoolean());
        // Allowed in, an order that does not exist is "not found"; not allowed, the door stays shut.
        Assert.Equal(allowed ? HttpStatusCode.NotFound : HttpStatusCode.Forbidden, accept.StatusCode);
        Assert.Equal(allowed ? HttpStatusCode.OK : HttpStatusCode.Forbidden, partners.StatusCode);
    }

    [Fact]
    public async Task Store_staff_keep_their_buttons_whatever_the_setting()
    {
        if (ApiHarness.ConnectionString is null) { return; }
        using var staff = await api.ClientAsync(ApiHarness.StoreStaff);

        using var list = await staff.GetAsync("/api/orders/paged");

        Assert.True(JsonDocument.Parse(await list.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("canOperate").GetBoolean());
    }
}
