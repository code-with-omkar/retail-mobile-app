using System.Security.Cryptography;
using FluentValidation;
using FluentValidation.Results;
using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Application.Validators;
using QuickCommerce.Domain;

namespace QuickCommerce.Application.Services;

public sealed class StoreRegistrationService(
    IStoreRegistrationStore store,
    RegistrationAccessResolver access,
    ISensitiveDataProtector protector,
    StoreRegistrationDraftValidator draftValidator,
    StoreRegistrationSubmitValidator submitValidator,
    RegistrationSettings registrationSettings,
    IStoreRegistrationNotifier notifier,
    TimeProvider clock) : IStoreRegistrationService
{
    private const string ReferenceAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    private const string NotFoundMessage = "We could not find that application.";

    // ---------- public (the store applies for itself) ----------

    public async Task<StoreRegistrationResult<StoreRegistrationResponse?>> GetApplicationAsync(string? applicantToken, CancellationToken cancellationToken = default)
    {
        var (phone, _, registration) = await access.ForApplicantAsync(applicantToken, cancellationToken);
        if (phone is null) return new(StoreRegistrationOutcome.Unauthorized, Message: RegistrationAccessResolver.SessionExpired);
        return new(StoreRegistrationOutcome.Succeeded, registration is null ? null : Map(registration));
    }

    public async Task<StoreRegistrationResult<StoreRegistrationResponse>> SaveApplicationAsync(string? applicantToken, StoreRegistrationRequest request, CancellationToken cancellationToken = default)
    {
        var (phone, organizationId, registration) = await access.ForApplicantAsync(applicantToken, cancellationToken);
        if (phone is null) return new(StoreRegistrationOutcome.Unauthorized, Message: RegistrationAccessResolver.SessionExpired);
        if (organizationId is null) return new(StoreRegistrationOutcome.Invalid, Message: "Store registration is not available right now.");
        if (registration is { Status: StoreRegistrationStatus.Approved }) return Conflict("A store is already registered with this number.");
        if (registration is { Status: StoreRegistrationStatus.Submitted }) return Conflict("Your application is already under review.");

        var phoneLocked = request with { OwnerPhone = phone };
        var validation = await draftValidator.ValidateAsync(phoneLocked, cancellationToken);
        if (!validation.IsValid) return Invalid<StoreRegistrationResponse>(validation);

        if (registration is null or { Status: StoreRegistrationStatus.Rejected })
        {
            registration = new StoreRegistration { ReferenceCode = await NewReferenceAsync(cancellationToken), OrganizationId = organizationId.Value, Source = StoreRegistrationSource.Self, CreatedBy = $"phone:{phone}", PhoneVerifiedAt = Now };
            Apply(registration, phoneLocked);
            await store.AddAsync(registration, cancellationToken);
            return Ok(registration);
        }

        Apply(registration, phoneLocked);
        registration.PhoneVerifiedAt ??= Now;
        registration.UpdatedAt = Now;
        registration.UpdatedBy = $"phone:{phone}";
        await store.SaveAsync(cancellationToken);
        return Ok(registration);
    }

    public async Task<StoreRegistrationResult<StoreRegistrationResponse>> SubmitApplicationAsync(string? applicantToken, CancellationToken cancellationToken = default)
    {
        var granted = await access.ForApplicantOwnAsync(applicantToken, cancellationToken);
        if (!granted.Allowed) return new(granted.Failure, Message: granted.Message);
        return await SubmitCoreAsync(granted.Registration!, granted.Actor, cancellationToken);
    }

    public async Task<StoreRegistrationResult<StoreRegistrationStatusResponse>> GetPublicStatusAsync(StoreRegistrationStatusQuery query, CancellationToken cancellationToken = default)
    {
        var reference = query.Reference?.Trim().ToUpperInvariant();
        var phone = AccountRules.NormalizePhone(query.Phone);
        var registration = string.IsNullOrEmpty(reference) ? null : await store.FindByReferenceAsync(reference, cancellationToken);

        // Same answer for an unknown reference and a wrong phone, so a reference cannot be probed.
        if (registration is null || phone is null || registration.Status == StoreRegistrationStatus.Draft ||
            !CryptographicOperations.FixedTimeEquals(System.Text.Encoding.UTF8.GetBytes(phone), System.Text.Encoding.UTF8.GetBytes(registration.OwnerPhone ?? string.Empty)))
        {
            return new(StoreRegistrationOutcome.NotFound, Message: NotFoundMessage);
        }

        return new(StoreRegistrationOutcome.Succeeded, new StoreRegistrationStatusResponse(registration.ReferenceCode, registration.Status, registration.SubmittedAt, registration.ReviewNote));
    }

    // ---------- admin on behalf of a store ----------

    public async Task<StoreRegistrationResult<StoreRegistrationResponse>> CreateDraftAsync(StoreRegistrationRequest request, CancellationToken cancellationToken = default)
    {
        var scope = await AdminScopeAsync(cancellationToken);
        if (scope is null) return Forbidden();
        var validation = await draftValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid) return Invalid<StoreRegistrationResponse>(validation);

        var registration = new StoreRegistration
        {
            ReferenceCode = await NewReferenceAsync(cancellationToken), OrganizationId = scope.OrganizationId, Source = StoreRegistrationSource.Admin,
            RegisteredByUserId = scope.UserId, CreatedBy = scope.UserId.ToString()
        };
        Apply(registration, request);
        await store.AddAsync(registration, cancellationToken);
        return Ok(registration);
    }

    public async Task<StoreRegistrationResult<StoreRegistrationResponse>> UpdateAsync(Guid id, StoreRegistrationRequest request, CancellationToken cancellationToken = default)
    {
        var scope = await AdminScopeAsync(cancellationToken);
        if (scope is null) return Forbidden();
        var registration = await FindAsync(id, scope, cancellationToken);
        if (registration is null) return NotFound();
        if (registration.Status is not (StoreRegistrationStatus.Draft or StoreRegistrationStatus.NeedsInfo)) return Conflict("Only a draft or an application waiting for more information can be edited.");
        var validation = await draftValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid) return Invalid<StoreRegistrationResponse>(validation);

        Apply(registration, request);
        Touch(registration, scope.UserId);
        await store.SaveAsync(cancellationToken);
        return Ok(registration);
    }

    public async Task<StoreRegistrationResult<StoreRegistrationResponse>> SubmitAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var granted = await access.ForAdminAsync(id, cancellationToken);
        if (!granted.Allowed) return new(granted.Failure, Message: granted.Message);
        return await SubmitCoreAsync(granted.Registration!, granted.Actor, cancellationToken);
    }

    private async Task<StoreRegistrationResult<StoreRegistrationResponse>> SubmitCoreAsync(StoreRegistration registration, string actor, CancellationToken cancellationToken)
    {
        if (registration.Status is not (StoreRegistrationStatus.Draft or StoreRegistrationStatus.NeedsInfo)) return Conflict("This application has already been submitted.");

        var validation = await submitValidator.ValidateAsync(ToRequest(registration), cancellationToken);
        var errors = validation.Errors.Select(e => e.ErrorMessage).Distinct().ToList();
        errors.AddRange(StoreDocumentRules.Missing(registration).Select(type => $"Upload the {StoreDocumentRules.Label(type).ToLowerInvariant()}."));
        if (errors.Count > 0) return new(StoreRegistrationOutcome.Invalid, Message: "Please correct the highlighted details.", Errors: errors);

        registration.Status = StoreRegistrationStatus.Submitted;
        registration.SubmittedAt = Now;
        registration.ReviewNote = null;
        registration.UpdatedAt = Now;
        registration.UpdatedBy = actor;
        await store.SaveAsync(cancellationToken);
        return Ok(registration);
    }

    // ---------- review ----------

    public async Task<StoreRegistrationResult<IReadOnlyList<StoreRegistrationResponse>>> ListAsync(StoreRegistrationStatus? status, CancellationToken cancellationToken = default)
    {
        var scope = await AdminScopeAsync(cancellationToken);
        if (scope is null) return new(StoreRegistrationOutcome.Unauthorized, Message: "Only an administrator can manage store registrations.");
        var items = await store.ListAsync(scope.OrganizationId, status, cancellationToken);
        return new(StoreRegistrationOutcome.Succeeded, items.Select(Map).ToList());
    }

    public async Task<StoreRegistrationResult<StoreRegistrationResponse>> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var scope = await AdminScopeAsync(cancellationToken);
        if (scope is null) return Forbidden();
        var registration = await FindAsync(id, scope, cancellationToken);
        return registration is null ? NotFound() : Ok(registration);
    }

    public async Task<StoreRegistrationResult<StoreRegistrationResponse>> ApproveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var scope = await AdminScopeAsync(cancellationToken);
        if (scope is null) return Forbidden();
        var registration = await FindAsync(id, scope, cancellationToken);
        if (registration is null) return NotFound();
        if (registration.Status != StoreRegistrationStatus.Submitted) return Conflict("Only a submitted application can be approved.");
        if (registration.RegisteredByUserId == scope.UserId) return new(StoreRegistrationOutcome.Unauthorized, Message: "An application cannot be approved by the admin who entered it.");

        var validation = await submitValidator.ValidateAsync(ToRequest(registration), cancellationToken);
        if (!validation.IsValid) return Invalid<StoreRegistrationResponse>(validation);
        if (StoreDocumentRules.Missing(registration).Count > 0) return Conflict("Required documents are missing.");
        if (await store.StoreNameExistsAsync(registration.OrganizationId, registration.StoreName!, cancellationToken)) return Conflict("A store with this name already exists.");

        var newStore = new Store
        {
            OrganizationId = registration.OrganizationId, Name = registration.StoreName!, Address = registration.Address!,
            Latitude = registration.Latitude!.Value, Longitude = registration.Longitude!.Value, ServiceRadiusKm = registration.ServiceRadiusKm!.Value,
            PhoneNumber = registration.StorePhone ?? registration.OwnerPhone, IsActive = true
        };
        registration.Status = StoreRegistrationStatus.Approved;
        registration.StoreId = newStore.Id;
        registration.ReviewedByUserId = scope.UserId;
        registration.ReviewedAt = Now;
        registration.ReviewNote = null;
        Touch(registration, scope.UserId);
        if (!await store.TryApproveAsync(registration, newStore, cancellationToken)) return Conflict("A store with this name already exists.");
        await notifier.NotifyDecisionAsync(registration, cancellationToken);
        return Ok(registration);
    }

    public Task<StoreRegistrationResult<StoreRegistrationResponse>> RequestInfoAsync(Guid id, string note, CancellationToken cancellationToken = default) =>
        DecideAsync(id, StoreRegistrationStatus.NeedsInfo, note, "Say what information is needed.", cancellationToken);

    public Task<StoreRegistrationResult<StoreRegistrationResponse>> RejectAsync(Guid id, string reason, CancellationToken cancellationToken = default) =>
        DecideAsync(id, StoreRegistrationStatus.Rejected, reason, "A rejection reason is required.", cancellationToken);

    private async Task<StoreRegistrationResult<StoreRegistrationResponse>> DecideAsync(Guid id, StoreRegistrationStatus target, string? note, string missingNoteMessage, CancellationToken cancellationToken)
    {
        var scope = await AdminScopeAsync(cancellationToken);
        if (scope is null) return Forbidden();
        var registration = await FindAsync(id, scope, cancellationToken);
        if (registration is null) return NotFound();
        if (registration.Status != StoreRegistrationStatus.Submitted) return Conflict("Only a submitted application can be reviewed.");
        var cleanNote = StoreRegistrationRules.Clean(note);
        if (cleanNote is null) return new(StoreRegistrationOutcome.Invalid, Message: missingNoteMessage);
        if (cleanNote.Length > 1000) return new(StoreRegistrationOutcome.Invalid, Message: "The note can be at most 1000 characters.");

        registration.Status = target;
        registration.ReviewNote = cleanNote;
        registration.ReviewedByUserId = scope.UserId;
        registration.ReviewedAt = Now;
        Touch(registration, scope.UserId);
        await store.SaveAsync(cancellationToken);
        await notifier.NotifyDecisionAsync(registration, cancellationToken);
        return Ok(registration);
    }

    // ---------- helpers ----------

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private Task<AuthorizationScope?> AdminScopeAsync(CancellationToken cancellationToken) => access.AdminScopeAsync(cancellationToken);

    private async Task<StoreRegistration?> FindAsync(Guid id, AuthorizationScope scope, CancellationToken cancellationToken)
    {
        var registration = await store.GetAsync(id, cancellationToken);
        return registration is not null && registration.OrganizationId == scope.OrganizationId ? registration : null;
    }

    private void Touch(StoreRegistration registration, Guid userId)
    {
        registration.UpdatedAt = Now;
        registration.UpdatedBy = userId.ToString();
    }

    private async Task<string> NewReferenceAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var characters = new char[8];
            for (var i = 0; i < characters.Length; i++) characters[i] = ReferenceAlphabet[RandomNumberGenerator.GetInt32(ReferenceAlphabet.Length)];
            var code = "SR-" + new string(characters);
            if (!await store.ReferenceExistsAsync(code, cancellationToken)) return code;
        }

        throw new InvalidOperationException("Could not generate a unique registration reference.");
    }

    /// <summary>Copies the normalized form onto the registration. A blank bank account number keeps the stored one.</summary>
    private void Apply(StoreRegistration registration, StoreRegistrationRequest request)
    {
        registration.StoreName = StoreRegistrationRules.Clean(request.StoreName);
        registration.Address = StoreRegistrationRules.Clean(request.Address);
        registration.Latitude = request.Latitude;
        registration.Longitude = request.Longitude;
        registration.ServiceRadiusKm = request.ServiceRadiusKm;
        registration.StorePhone = AccountRules.NormalizePhone(request.StorePhone);
        registration.OwnerName = StoreRegistrationRules.Clean(request.OwnerName);
        registration.OwnerPhone = AccountRules.NormalizePhone(request.OwnerPhone);
        registration.OwnerEmail = StoreRegistrationRules.Clean(request.OwnerEmail)?.ToLowerInvariant();
        registration.Pan = StoreRegistrationRules.Upper(request.Pan);
        registration.GstNumber = StoreRegistrationRules.Upper(request.GstNumber);
        registration.LicenseNumber = StoreRegistrationRules.Clean(request.LicenseNumber);
        registration.BankAccountHolder = StoreRegistrationRules.Clean(request.BankAccountHolder);
        registration.BankIfsc = StoreRegistrationRules.Upper(request.BankIfsc);
        var account = StoreRegistrationRules.Digits(request.BankAccountNumber);
        if (account is not null)
        {
            registration.BankAccountProtected = protector.Protect(account);
            registration.BankAccountLast4 = account[^4..];
        }
    }

    private StoreRegistrationRequest ToRequest(StoreRegistration r) => new(
        r.StoreName, r.Address, r.Latitude, r.Longitude, r.ServiceRadiusKm, r.StorePhone, r.OwnerName, r.OwnerPhone, r.OwnerEmail,
        r.Pan, r.GstNumber, r.LicenseNumber, r.BankAccountHolder, r.BankAccountProtected is null ? null : protector.Unprotect(r.BankAccountProtected), r.BankIfsc);

    internal static StoreRegistrationResponse Map(StoreRegistration r) => new(
        r.Id, r.ReferenceCode, r.Source, r.Status, r.StoreName, r.Address, r.Latitude, r.Longitude, r.ServiceRadiusKm, r.StorePhone,
        r.OwnerName, r.OwnerPhone, r.OwnerEmail, r.Pan, r.GstNumber, r.LicenseNumber, r.BankAccountHolder, r.BankAccountLast4, r.BankIfsc,
        r.RegisteredByUserId, r.SubmittedAt, r.ReviewedAt, r.ReviewNote, r.StoreId, r.CreatedAt,
        r.PhoneVerifiedAt is not null,
        r.Documents.OrderBy(d => d.Type).Select(d => new StoreDocumentResponse(d.Id, d.Type, d.FileName, d.ContentType, d.SizeBytes, d.UploadedAt)).ToList(),
        StoreDocumentRules.Missing(r));

    private static StoreRegistrationResult<StoreRegistrationResponse> Ok(StoreRegistration r) => new(StoreRegistrationOutcome.Succeeded, Map(r));
    private static StoreRegistrationResult<StoreRegistrationResponse> Forbidden() => new(StoreRegistrationOutcome.Unauthorized, Message: "Only an administrator can manage store registrations.");
    private static StoreRegistrationResult<StoreRegistrationResponse> NotFound() => new(StoreRegistrationOutcome.NotFound, Message: NotFoundMessage);
    private static StoreRegistrationResult<StoreRegistrationResponse> Conflict(string message) => new(StoreRegistrationOutcome.Conflict, Message: message);

    private static StoreRegistrationResult<T> Invalid<T>(ValidationResult validation) =>
        new(StoreRegistrationOutcome.Invalid, Message: "Please correct the highlighted details.", Errors: validation.Errors.Select(e => e.ErrorMessage).Distinct().ToList());
}
