using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Domain;

namespace QuickCommerce.Application.Services;

/// <summary>The application a caller may work on, and who they are for audit fields. Failure says why not.</summary>
public sealed record RegistrationAccess(StoreRegistration? Registration, string Actor, StoreRegistrationOutcome Failure = StoreRegistrationOutcome.Succeeded, string? Message = null)
{
    public bool Allowed => Registration is not null;
}

/// <summary>Decides which application a request may touch: any in the admin's organization, or the verified phone's own.</summary>
public sealed class RegistrationAccessResolver(IStoreRegistrationStore store, IAuthorizationScopeService scopes, IPhoneVerificationService phones, RegistrationSettings registrationSettings)
{
    public const string NotFound = "We could not find that application.";
    public const string SessionExpired = "Your phone verification has expired. Verify your number again to continue.";

    public async Task<AuthorizationScope?> AdminScopeAsync(CancellationToken cancellationToken)
    {
        var scope = await scopes.ResolveAsync(cancellationToken);
        return scope is { IsApplicationAdmin: true } ? scope : null;
    }

    public async Task<RegistrationAccess> ForAdminAsync(Guid id, CancellationToken cancellationToken)
    {
        var scope = await AdminScopeAsync(cancellationToken);
        if (scope is null) return new(null, "", StoreRegistrationOutcome.Unauthorized, "Only an administrator can manage store registrations.");
        var registration = await store.GetAsync(id, cancellationToken);
        return registration is not null && registration.OrganizationId == scope.OrganizationId
            ? new(registration, scope.UserId.ToString())
            : new(null, "", StoreRegistrationOutcome.NotFound, NotFound);
    }

    /// <summary>The verified phone's latest application. <paramref name="registration"/> is null when they have none yet.</summary>
    public async Task<(string? Phone, Guid? OrganizationId, StoreRegistration? Registration)> ForApplicantAsync(string? token, CancellationToken cancellationToken)
    {
        var phone = await phones.ResolvePhoneAsync(token, cancellationToken);
        if (phone is null) return (null, null, null);
        var organizationId = await store.ResolveOrganizationAsync(registrationSettings.OrganizationId, cancellationToken);
        if (organizationId is null) return (phone, null, null);
        return (phone, organizationId, await store.FindLatestSelfByPhoneAsync(organizationId.Value, phone, cancellationToken));
    }

    public async Task<RegistrationAccess> ForApplicantOwnAsync(string? token, CancellationToken cancellationToken)
    {
        var (phone, organizationId, registration) = await ForApplicantAsync(token, cancellationToken);
        if (phone is null) return new(null, "", StoreRegistrationOutcome.Unauthorized, SessionExpired);
        if (organizationId is null || registration is null) return new(null, "", StoreRegistrationOutcome.NotFound, NotFound);
        return new(registration, $"phone:{phone}");
    }
}
