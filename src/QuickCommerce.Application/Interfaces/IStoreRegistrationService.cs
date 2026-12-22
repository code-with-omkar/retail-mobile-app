using QuickCommerce.Application.DTOs;
using QuickCommerce.Domain;

namespace QuickCommerce.Application.Interfaces;

public enum StoreRegistrationOutcome { Succeeded, Invalid, Unauthorized, NotFound, Conflict }

public sealed record StoreRegistrationResult<T>(StoreRegistrationOutcome Outcome, T? Value = default, string? Message = null, IReadOnlyList<string>? Errors = null)
{
    public bool Succeeded => Outcome == StoreRegistrationOutcome.Succeeded;
}

/// <summary>
/// Store onboarding. A store applies anonymously (<see cref="SubmitPublicAsync"/>) or an admin enters the application on its
/// behalf (draft, edit, submit). Admins then review: approve (creates the store), ask for more information, or reject.
/// </summary>
public interface IStoreRegistrationService
{
    Task<StoreRegistrationResult<StoreRegistrationReceipt>> SubmitPublicAsync(StoreRegistrationRequest request, CancellationToken cancellationToken = default);
    Task<StoreRegistrationResult<StoreRegistrationStatusResponse>> GetPublicStatusAsync(StoreRegistrationStatusQuery query, CancellationToken cancellationToken = default);

    Task<StoreRegistrationResult<StoreRegistrationResponse>> CreateDraftAsync(StoreRegistrationRequest request, CancellationToken cancellationToken = default);
    Task<StoreRegistrationResult<StoreRegistrationResponse>> UpdateAsync(Guid id, StoreRegistrationRequest request, CancellationToken cancellationToken = default);
    Task<StoreRegistrationResult<StoreRegistrationResponse>> SubmitAsync(Guid id, CancellationToken cancellationToken = default);
    Task<StoreRegistrationResult<IReadOnlyList<StoreRegistrationResponse>>> ListAsync(StoreRegistrationStatus? status, CancellationToken cancellationToken = default);
    Task<StoreRegistrationResult<StoreRegistrationResponse>> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<StoreRegistrationResult<StoreRegistrationResponse>> ApproveAsync(Guid id, CancellationToken cancellationToken = default);
    Task<StoreRegistrationResult<StoreRegistrationResponse>> RequestInfoAsync(Guid id, string note, CancellationToken cancellationToken = default);
    Task<StoreRegistrationResult<StoreRegistrationResponse>> RejectAsync(Guid id, string reason, CancellationToken cancellationToken = default);
}

/// <summary>Encrypts values that must not sit in the database in clear text (bank account numbers).</summary>
public interface ISensitiveDataProtector
{
    string Protect(string value);
    string Unprotect(string protectedValue);
}

/// <summary>Persistence for store registrations, kept narrow so the workflow rules can be tested without a database.</summary>
public interface IStoreRegistrationStore
{
    Task<Guid?> ResolveOrganizationAsync(Guid? configuredOrganizationId, CancellationToken cancellationToken = default);
    Task<bool> ReferenceExistsAsync(string referenceCode, CancellationToken cancellationToken = default);
    Task AddAsync(StoreRegistration registration, CancellationToken cancellationToken = default);
    Task<StoreRegistration?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<StoreRegistration?> FindByReferenceAsync(string referenceCode, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StoreRegistration>> ListAsync(Guid organizationId, StoreRegistrationStatus? status, CancellationToken cancellationToken = default);
    Task<bool> StoreNameExistsAsync(Guid organizationId, string name, CancellationToken cancellationToken = default);

    /// <summary>Saves tracked changes to an existing registration.</summary>
    Task SaveAsync(CancellationToken cancellationToken = default);

    /// <summary>Creates the store and saves the approved registration in one transaction. False when the store name was taken meanwhile (unique index).</summary>
    Task<bool> TryApproveAsync(StoreRegistration registration, Store store, CancellationToken cancellationToken = default);
}
