using System.Data.Common;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QuickCommerce.Application.Services;
using QuickCommerce.Domain;
using QuickCommerce.Infrastructure.Persistence;

namespace QuickCommerce.Infrastructure.Security;

/// <summary>
/// What the first administrator is made from: the Bootstrap:Administrator settings of a new server (see docs/CONFIGURATION.md).
/// The defaults are the safe ones. The looser values are for development and testing, and are refused in the Production environment.
/// </summary>
public sealed record FirstAdministratorSettings(
    string? Email, string? FirstName, string? LastName, string? Password, Guid? OrganizationId,
    bool RequirePasswordChange = true, int MinPasswordLength = FirstAdministratorSettings.DefaultMinPasswordLength)
{
    public const string Section = "Bootstrap:Administrator";

    /// <summary>Stricter than for other accounts: this one can do everything.</summary>
    public const int DefaultMinPasswordLength = 12;

    private static readonly FirstAdministratorSettings Off = new(null, null, null, null, null);

    public static FirstAdministratorSettings From(IConfiguration configuration, bool production)
    {
        var section = configuration.GetSection(Section);
        if (!Flag(section, "Enabled", true))
        {
            return Off;
        }

        var organization = section["OrganizationId"] is { Length: > 0 } own ? own : configuration["Registration:OrganizationId"];
        Guid? organizationId = null;
        if (!string.IsNullOrWhiteSpace(organization))
        {
            organizationId = Guid.TryParse(organization, out var parsed) ? parsed : throw Invalid("the organization id is not a valid id.");
        }

        var minimum = DefaultMinPasswordLength;
        if (section["MinPasswordLength"] is { Length: > 0 } written
            && (!int.TryParse(written, out minimum) || minimum < PasswordPolicy.MinLength || minimum > PasswordPolicy.MaxLength))
        {
            throw Invalid($"MinPasswordLength must be a number from {PasswordPolicy.MinLength} to {PasswordPolicy.MaxLength}.");
        }

        var settings = new FirstAdministratorSettings(
            section["Email"]?.Trim(), section["FirstName"]?.Trim(), section["LastName"]?.Trim(), section["Password"], organizationId,
            Flag(section, "RequirePasswordChange", true), minimum);
        if (production && !settings.IsEmpty && (!settings.RequirePasswordChange || settings.MinPasswordLength < DefaultMinPasswordLength))
        {
            throw Invalid($"in Production the password must be changed at the first sign-in and be at least {DefaultMinPasswordLength} characters.");
        }

        return settings;
    }

    /// <summary>Nothing set, or switched off: the server starts as usual.</summary>
    public bool IsEmpty => string.IsNullOrWhiteSpace(Email) && string.IsNullOrWhiteSpace(Password);

    internal static InvalidOperationException Invalid(string problem) => new($"{Section}: {problem}");

    private static bool Flag(IConfiguration section, string key, bool otherwise) =>
        section[key] is not { Length: > 0 } text ? otherwise : bool.TryParse(text, out var value) ? value : throw Invalid($"{key} must be true or false.");
}

public enum FirstAdministratorOutcome
{
    NotConfigured,
    AlreadyExists,
    Created,
}

/// <summary>
/// Makes the first administrator of a new server, where nobody has a password yet. It acts only while the organization has no administrator who
/// can sign in, so leaving the settings in place changes nothing. Unless the settings say otherwise, the password given is temporary and
/// must be changed at the first sign-in.
/// It never promotes or takes over an account that is not already an administrator, and never writes the password to the log.
/// </summary>
public sealed class FirstAdministrator(QuickCommerceDbContext db, IPasswordHasher<User> hasher)
{
    private const string CreatedBy = "bootstrap";

    public async Task<FirstAdministratorOutcome> EnsureAsync(FirstAdministratorSettings settings, CancellationToken cancellationToken = default)
    {
        if (settings.IsEmpty)
        {
            return FirstAdministratorOutcome.NotConfigured;
        }

        var organizationId = await OrganizationAsync(settings.OrganizationId, cancellationToken);
        var someoneCanSignIn = await db.Users.AnyAsync(
            user => user.OrganizationId == organizationId && user.IsActive && (user.Role == Role.ApplicationAdmin || user.Role == Role.Admin)
                && user.Credential != null && user.Credential.IsActive,
            cancellationToken);
        if (someoneCanSignIn)
        {
            return FirstAdministratorOutcome.AlreadyExists;
        }

        var (email, password) = Check(settings);
        var subject = email.ToLowerInvariant();
        var matches = await db.Users.Include(user => user.Credential)
            .Where(user => user.ExternalSubject == subject || (user.Email != null && user.Email.ToLower() == subject))
            .ToListAsync(cancellationToken);
        var user = matches.Count switch
        {
            0 => await AddAsync(settings, organizationId, email, subject, cancellationToken),
            1 when matches[0].OrganizationId == organizationId && matches[0].IsActive && matches[0].Role is Role.ApplicationAdmin or Role.Admin => matches[0],
            _ => throw Invalid("that email already belongs to an account that is not an active administrator of this organization. Use another email.")
        };

        var hash = hasher.HashPassword(user, password);
        if (user.Credential is null)
        {
            db.UserCredentials.Add(new UserCredential { UserId = user.Id, PasswordHash = hash, MustChangePassword = settings.RequirePasswordChange, CreatedBy = CreatedBy });
        }
        else
        {
            // The account's password had been switched off: this one replaces it.
            user.Credential.PasswordHash = hash;
            user.Credential.PasswordChangedAt = DateTime.UtcNow;
            user.Credential.MustChangePassword = settings.RequirePasswordChange;
            user.Credential.FailedLoginCount = 0;
            user.Credential.LockedUntil = null;
            user.Credential.IsActive = true;
            user.Credential.UpdatedAt = DateTime.UtcNow;
            user.Credential.UpdatedBy = CreatedBy;
        }

        await db.SaveChangesAsync(cancellationToken);
        return FirstAdministratorOutcome.Created;
    }

    private async Task<Guid> OrganizationAsync(Guid? configured, CancellationToken cancellationToken)
    {
        if (configured is { } id)
        {
            return await db.Organizations.AnyAsync(organization => organization.Id == id && organization.IsActive, cancellationToken)
                ? id
                : throw Invalid("the organization id does not match an active organization.");
        }

        var active = await db.Organizations.Where(organization => organization.IsActive).Select(organization => organization.Id).Take(2).ToListAsync(cancellationToken);
        return active.Count == 1 ? active[0] : throw Invalid($"set {FirstAdministratorSettings.Section}:OrganizationId, as there is not exactly one active organization.");
    }

    private static (string Email, string Password) Check(FirstAdministratorSettings settings)
    {
        if (settings.Email is not { Length: > 0 and <= 256 } email || !System.Net.Mail.MailAddress.TryCreate(email, out var address) || address.Address != email)
        {
            throw Invalid("Email is missing or is not an email address.");
        }

        if (settings.Password is not { } password || password.Length < settings.MinPasswordLength)
        {
            throw Invalid($"Password must be at least {settings.MinPasswordLength} characters.");
        }

        return PasswordPolicy.Check(password, email) is { } problem ? throw Invalid(problem) : (email, password);
    }

    private async Task<User> AddAsync(FirstAdministratorSettings settings, Guid organizationId, string email, string subject, CancellationToken cancellationToken)
    {
        var role = await db.AuthorizationRoles.SingleOrDefaultAsync(item => item.Code == nameof(Role.ApplicationAdmin) && item.IsActive, cancellationToken)
            ?? throw Invalid("the administrator role is missing. Apply the database updates first.");
        var first = string.IsNullOrWhiteSpace(settings.FirstName) ? "Application" : settings.FirstName;
        var last = string.IsNullOrWhiteSpace(settings.LastName) ? "Administrator" : settings.LastName;
        var user = new User
        {
            ExternalSubject = subject,
            DisplayName = $"{first} {last}",
            FirstName = first,
            LastName = last,
            Email = email,
            OrganizationId = organizationId,
            Role = Role.ApplicationAdmin,
            IsActive = true,
        };
        user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id, IsActive = true });
        db.Users.Add(user);
        return user;
    }

    private static InvalidOperationException Invalid(string problem) => FirstAdministratorSettings.Invalid(problem);
}

/// <summary>Runs <see cref="FirstAdministrator"/> when the API starts. Wrong settings stop the start with a message saying what to correct.</summary>
public sealed class FirstAdministratorSeedService(IServiceScopeFactory scopeFactory, IConfiguration configuration, IHostEnvironment environment, ILogger<FirstAdministratorSeedService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var settings = FirstAdministratorSettings.From(configuration, environment.IsProduction());
        if (settings.IsEmpty)
        {
            return;
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var maker = new FirstAdministrator(scope.ServiceProvider.GetRequiredService<QuickCommerceDbContext>(), scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>());
            var outcome = await maker.EnsureAsync(settings, cancellationToken);
            if (outcome == FirstAdministratorOutcome.Created)
            {
                logger.LogWarning("The first administrator was created. Sign in, then remove the {Section} settings from the server.", FirstAdministratorSettings.Section);
            }
            else
            {
                logger.LogWarning("An administrator can already sign in, so the {Section} settings were ignored. Remove them from the server.", FirstAdministratorSettings.Section);
            }
        }
        catch (DbException exception)
        {
            logger.LogError(exception, "The first administrator was not created because the database is not ready. Apply the database updates and restart.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
