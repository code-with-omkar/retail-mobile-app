using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QuickCommerce.Domain;
using QuickCommerce.Infrastructure.Persistence;
using QuickCommerce.Infrastructure.Security;
using Xunit;

namespace QuickCommerce.Tests;

/// <summary>
/// Switching off the sample accounts (opt-in, disposable database). The tests use stand-in accounts in an organization of their own, because
/// other tests sign in with the seeded ones.
/// </summary>
[Collection("SqlServer")]
public sealed class SampleAccountsTests : IClassFixture<ApiHarness>
{
    private readonly ApiHarness api;

    public SampleAccountsTests(ApiHarness api) => this.api = api;

    private static User Person(Guid organizationId, string? email, Role role) => new()
    {
        ExternalSubject = $"sample-{Guid.NewGuid():N}", Email = email, DisplayName = "Someone", OrganizationId = organizationId, Role = role, IsActive = true,
    };

    [Fact]
    public async Task Every_account_the_database_comes_with_is_listed()
    {
        if (ApiHarness.ConnectionString is null) { return; }
        await api.PrepareAsync();
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuickCommerceDbContext>();

        var seeded = await db.Users.Where(user => user.CreatedBy == "seed").Select(user => user.Id).ToListAsync();

        Assert.Equal(seeded.OrderBy(id => id), SampleAccounts.Seeded.OrderBy(id => id));
    }

    [Fact]
    public async Task Samples_stay_on_until_a_real_administrator_can_sign_in_and_changed_accounts_are_left_alone()
    {
        if (ApiHarness.ConnectionString is null) { return; }
        await api.PrepareAsync();
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuickCommerceDbContext>();
        var organization = new Organization { Name = $"Samples {Guid.NewGuid():N}", IsActive = true };
        db.Organizations.Add(organization);
        var admin = Person(organization.Id, $"{Guid.NewGuid():N}@example.test", Role.Admin);
        var shopper = Person(organization.Id, null, Role.Customer);
        var adopted = Person(organization.Id, $"{Guid.NewGuid():N}@shop.in", Role.StoreStaff);
        var real = Person(organization.Id, $"{Guid.NewGuid():N}@shop.in", Role.ApplicationAdmin);
        db.Users.AddRange(admin, shopper, adopted, real);
        db.RefreshTokens.Add(new RefreshToken { UserId = admin.Id, TokenHash = Guid.NewGuid().ToString("N"), ExpiresAt = DateTime.UtcNow.AddDays(1) });
        await db.SaveChangesAsync();
        Guid[] samples = [admin.Id, shopper.Id, adopted.Id];
        var service = new SampleAccounts(db);
        try
        {
            // The real administrator has no password yet.
            Assert.Equal((SampleAccountOutcome.NoRealAdministrator, 0), await service.DisableAsync(samples));
            Assert.True(admin.IsActive);

            db.UserCredentials.Add(new UserCredential { UserId = real.Id, PasswordHash = "x" });
            await db.SaveChangesAsync();

            Assert.Equal((SampleAccountOutcome.Done, 2), await service.DisableAsync(samples));
            Assert.Equal((SampleAccountOutcome.Done, 0), await service.DisableAsync(samples));
            Assert.False(admin.IsActive);
            Assert.False(shopper.IsActive);
            Assert.True(adopted.IsActive);
            Assert.True(real.IsActive);
            Assert.All(await db.RefreshTokens.Where(token => token.UserId == admin.Id).ToListAsync(), token => Assert.NotNull(token.RevokedAt));
        }
        finally
        {
            db.ChangeTracker.Clear();
            await db.Users.Where(user => user.OrganizationId == organization.Id).ExecuteUpdateAsync(change => change.SetProperty(user => user.IsActive, false));
            await db.Organizations.Where(item => item.Id == organization.Id).ExecuteUpdateAsync(change => change.SetProperty(item => item.IsActive, false));
        }
    }
}
