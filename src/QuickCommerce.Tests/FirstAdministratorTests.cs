using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using QuickCommerce.Domain;
using QuickCommerce.Infrastructure.Persistence;
using QuickCommerce.Infrastructure.Security;
using Xunit;

namespace QuickCommerce.Tests;

/// <summary>The first administrator of a new server (opt-in, disposable database). Each test uses an organization of its own, which has nobody yet.</summary>
[Collection("SqlServer")]
public sealed class FirstAdministratorTests : IClassFixture<ApiHarness>
{
    private const string Password = "Start-here-4821-now";
    private readonly ApiHarness api;

    public FirstAdministratorTests(ApiHarness api) => this.api = api;

    private static string NewEmail() => $"owner-{Guid.NewGuid():N}@example.test";

    private static FirstAdministratorSettings Settings(Guid organizationId, string? email, string? password = Password) => new(email, "Asha", "Patil", password, organizationId);

    private async Task<(IServiceScope Scope, QuickCommerceDbContext Db, FirstAdministrator Maker, Guid OrganizationId)> NewOrganizationAsync()
    {
        await api.PrepareAsync();
        var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuickCommerceDbContext>();
        var organization = new Organization { Name = $"New server {Guid.NewGuid():N}", IsActive = true };
        db.Organizations.Add(organization);
        await db.SaveChangesAsync();
        return (scope, db, new FirstAdministrator(db, scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>()), organization.Id);
    }

    /// <summary>Several active organizations would change what other tests see, so each one is switched off again.</summary>
    private static async Task CloseAsync(QuickCommerceDbContext db, Guid organizationId)
    {
        db.ChangeTracker.Clear();
        await db.Users.Where(user => user.OrganizationId == organizationId).ExecuteUpdateAsync(change => change.SetProperty(user => user.IsActive, false));
        await db.Organizations.Where(item => item.Id == organizationId).ExecuteUpdateAsync(change => change.SetProperty(item => item.IsActive, false));
    }

    [Fact]
    public void Settings_come_from_configuration_and_nothing_set_means_nothing_to_do()
    {
        var empty = FirstAdministratorSettings.From(new ConfigurationBuilder().Build(), production: true);
        var set = FirstAdministratorSettings.From(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Bootstrap:Administrator:Email"] = " owner@shop.in ",
            ["Registration:OrganizationId"] = "10000000-0000-0000-0000-000000000009",
        }).Build(), production: true);

        Assert.True(empty.IsEmpty);
        Assert.False(set.IsEmpty);
        Assert.Equal("owner@shop.in", set.Email);
        Assert.Equal(Guid.Parse("10000000-0000-0000-0000-000000000009"), set.OrganizationId);
        Assert.True(set.RequirePasswordChange);
        Assert.Equal(FirstAdministratorSettings.DefaultMinPasswordLength, set.MinPasswordLength);
        Assert.Throws<InvalidOperationException>(() => Read(production: false, ("OrganizationId", "first")));
    }

    private static FirstAdministratorSettings Read(bool production, params (string Key, string Value)[] values) => FirstAdministratorSettings.From(
        new ConfigurationBuilder().AddInMemoryCollection(values.ToDictionary(item => $"Bootstrap:Administrator:{item.Key}", item => (string?)item.Value)).Build(), production);

    [Fact]
    public void Testing_may_loosen_the_rules_but_production_may_not()
    {
        (string, string)[] loose = [("Email", "owner@shop.in"), ("Password", "short-9x"), ("RequirePasswordChange", "false"), ("MinPasswordLength", "8")];

        var testing = Read(production: false, loose);

        Assert.False(testing.RequirePasswordChange);
        Assert.Equal(8, testing.MinPasswordLength);
        Assert.Throws<InvalidOperationException>(() => Read(production: true, loose));
        Assert.Throws<InvalidOperationException>(() => Read(production: true, ("Email", "owner@shop.in"), ("MinPasswordLength", "8")));
        // Loose values with nobody to create are harmless, and so is switching it off.
        Assert.True(Read(production: true, ("MinPasswordLength", "8")).IsEmpty);
        Assert.True(Read(production: true, ("Enabled", "false"), ("Email", "owner@shop.in"), ("Password", "short")).IsEmpty);
    }

    [Theory]
    [InlineData("Enabled", "yes")]
    [InlineData("RequirePasswordChange", "0")]
    [InlineData("MinPasswordLength", "4")]
    [InlineData("MinPasswordLength", "twelve")]
    public void A_setting_that_cannot_be_read_is_refused(string key, string value) =>
        Assert.StartsWith(FirstAdministratorSettings.Section, Assert.Throws<InvalidOperationException>(() => Read(production: false, (key, value))).Message);

    [Fact]
    public async Task With_the_password_change_switched_off_the_tester_signs_straight_in()
    {
        if (ApiHarness.ConnectionString is null) { return; }
        var (scope, db, maker, organizationId) = await NewOrganizationAsync();
        using var _ = scope;
        var email = NewEmail();
        try
        {
            await maker.EnsureAsync(new FirstAdministratorSettings(email, null, null, "Test-8ch", organizationId, RequirePasswordChange: false, MinPasswordLength: 8));

            Assert.False(await db.UserCredentials.Where(item => item.User.Email == email).Select(item => item.MustChangePassword).SingleAsync());
        }
        finally
        {
            await CloseAsync(db, organizationId);
        }
    }

    [Fact]
    public async Task A_new_organization_gets_an_administrator_who_signs_in_and_must_change_the_password()
    {
        if (ApiHarness.ConnectionString is null) { return; }
        var (scope, db, maker, organizationId) = await NewOrganizationAsync();
        using var _ = scope;
        var email = NewEmail();
        try
        {
            Assert.Equal(FirstAdministratorOutcome.Created, await maker.EnsureAsync(Settings(organizationId, email)));

            using var client = await api.ClientAsync(null);
            using var signedIn = await client.PostAsJsonAsync("/api/auth/login", new { username = email, password = Password });
            Assert.Equal(HttpStatusCode.OK, signedIn.StatusCode);
            var user = JsonDocument.Parse(await signedIn.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("user");
            Assert.True(user.GetProperty("mustChangePassword").GetBoolean());
            Assert.Contains("ApplicationAdmin", user.GetProperty("roles").EnumerateArray().Select(role => role.GetString()));
            Assert.Equal(organizationId, user.GetProperty("organizationId").GetGuid());

            // Left in place, the settings do nothing more: no second account and no new password.
            Assert.Equal(FirstAdministratorOutcome.AlreadyExists, await maker.EnsureAsync(Settings(organizationId, NewEmail(), "Another-passw0rd-991")));
            Assert.Equal(1, await db.Users.CountAsync(item => item.OrganizationId == organizationId));
        }
        finally
        {
            await CloseAsync(db, organizationId);
        }
    }

    [Fact]
    public async Task An_administrator_without_a_password_is_given_one_and_nobody_else_is_promoted()
    {
        if (ApiHarness.ConnectionString is null) { return; }
        var (scope, db, maker, organizationId) = await NewOrganizationAsync();
        using var _ = scope;
        var shopper = NewEmail();
        var waiting = NewEmail();
        try
        {
            db.Users.Add(new User { ExternalSubject = shopper, Email = shopper, DisplayName = "A Shopper", OrganizationId = organizationId, Role = Role.Customer, IsActive = true });
            var administrator = new User { ExternalSubject = waiting, Email = waiting, DisplayName = "Waiting Admin", OrganizationId = organizationId, Role = Role.ApplicationAdmin, IsActive = true };
            db.Users.Add(administrator);
            await db.SaveChangesAsync();

            var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => maker.EnsureAsync(Settings(organizationId, shopper)));
            Assert.DoesNotContain(Password, refused.Message);
            Assert.Equal(FirstAdministratorOutcome.Created, await maker.EnsureAsync(Settings(organizationId, waiting.ToUpperInvariant())));

            var credential = await db.UserCredentials.SingleAsync(item => item.UserId == administrator.Id);
            Assert.True(credential.MustChangePassword);
            Assert.Equal(2, await db.Users.CountAsync(item => item.OrganizationId == organizationId));
        }
        finally
        {
            await CloseAsync(db, organizationId);
        }
    }

    [Fact]
    public async Task Starting_the_server_with_the_settings_creates_the_administrator()
    {
        if (ApiHarness.ConnectionString is null) { return; }
        var (scope, db, _, organizationId) = await NewOrganizationAsync();
        using var owned = scope;
        var email = NewEmail();
        try
        {
            using var started = api.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Bootstrap:Administrator:Email"] = email,
                ["Bootstrap:Administrator:Password"] = Password,
                ["Bootstrap:Administrator:OrganizationId"] = organizationId.ToString(),
            })));
            using var client = started.CreateClient();
            using var signedIn = await client.PostAsJsonAsync("/api/auth/login", new { username = email, password = Password });

            Assert.Equal(HttpStatusCode.OK, signedIn.StatusCode);
        }
        finally
        {
            await CloseAsync(db, organizationId);
        }
    }

    [Theory]
    [InlineData(null, Password)]
    [InlineData("not-an-email", Password)]
    [InlineData("owner-weak@example.test", null)]
    [InlineData("owner-weak@example.test", "Short-1pass")]
    public async Task Wrong_settings_are_refused_and_nothing_is_saved(string? email, string? password)
    {
        if (ApiHarness.ConnectionString is null) { return; }
        var (scope, db, maker, organizationId) = await NewOrganizationAsync();
        using var _ = scope;
        try
        {
            var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => maker.EnsureAsync(Settings(organizationId, email, password)));

            Assert.StartsWith(FirstAdministratorSettings.Section, refused.Message);
            Assert.Equal(0, await db.Users.CountAsync(item => item.OrganizationId == organizationId));
        }
        finally
        {
            await CloseAsync(db, organizationId);
        }
    }
}
