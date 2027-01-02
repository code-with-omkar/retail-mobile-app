using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QuickCommerce.Domain;
using QuickCommerce.Infrastructure.Persistence;

namespace QuickCommerce.Infrastructure.Security;

public enum SampleAccountOutcome
{
    /// <summary>No administrator of their own can sign in yet, so nothing was switched off: doing so could lock everyone out.</summary>
    NoRealAdministrator,
    Done,
}

/// <summary>
/// Switches off the sample accounts that come with a new database (setting Bootstrap:SampleAccounts:Disable, see docs/CONFIGURATION.md).
/// A sample account whose email has been changed to a real one is somebody's account now and is left alone. Nothing is deleted.
/// </summary>
public sealed class SampleAccounts(QuickCommerceDbContext db)
{
    public const string Setting = "Bootstrap:SampleAccounts:Disable";
    private const string SampleDomain = "@example.test";

    /// <summary>The users the database updates create: 40000000-0000-0000-0000-000000000001 to ...008.</summary>
    public static readonly IReadOnlyList<Guid> Seeded = Enumerable.Range(1, 8).Select(n => Guid.Parse($"40000000-0000-0000-0000-{n:D12}")).ToArray();

    public async Task<(SampleAccountOutcome Outcome, int Disabled)> DisableAsync(IReadOnlyCollection<Guid> sampleIds, CancellationToken cancellationToken = default)
    {
        var samples = (await db.Users.Where(user => sampleIds.Contains(user.Id) && user.IsActive).ToListAsync(cancellationToken))
            .Where(user => user.Email is null || user.Email.EndsWith(SampleDomain, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (samples.Count == 0)
        {
            return (SampleAccountOutcome.Done, 0);
        }

        var organizations = samples.Select(user => user.OrganizationId).Distinct().ToList();
        foreach (var organizationId in organizations)
        {
            var someoneElse = await db.Users.AnyAsync(
                user => user.OrganizationId == organizationId && user.IsActive && !sampleIds.Contains(user.Id)
                    && (user.Role == Role.ApplicationAdmin || user.Role == Role.Admin) && user.Credential != null && user.Credential.IsActive,
                cancellationToken);
            if (!someoneElse)
            {
                return (SampleAccountOutcome.NoRealAdministrator, 0);
            }
        }

        var ids = samples.Select(user => user.Id).ToList();
        var now = DateTime.UtcNow;
        foreach (var user in samples)
        {
            user.IsActive = false;
        }

        foreach (var token in await db.RefreshTokens.Where(token => ids.Contains(token.UserId) && token.RevokedAt == null).ToListAsync(cancellationToken))
        {
            token.RevokedAt = now;
        }

        await db.SaveChangesAsync(cancellationToken);
        return (SampleAccountOutcome.Done, samples.Count);
    }
}

/// <summary>Runs <see cref="SampleAccounts"/> at start when the setting asks for it. It runs after the first administrator is made.</summary>
public sealed class SampleAccountsService(IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<SampleAccountsService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var text = configuration[SampleAccounts.Setting];
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        if (!bool.TryParse(text, out var disable))
        {
            throw new InvalidOperationException($"{SampleAccounts.Setting} must be true or false.");
        }

        if (!disable)
        {
            return;
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var (outcome, count) = await new SampleAccounts(scope.ServiceProvider.GetRequiredService<QuickCommerceDbContext>()).DisableAsync(SampleAccounts.Seeded, cancellationToken);
            if (outcome == SampleAccountOutcome.NoRealAdministrator)
            {
                logger.LogWarning("The sample accounts were left on: create your own administrator who can sign in first, then restart.");
            }
            else
            {
                logger.LogInformation("Sample accounts switched off: {Count}", count);
            }
        }
        catch (DbException exception)
        {
            logger.LogError(exception, "The sample accounts were not switched off because the database is not ready.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
