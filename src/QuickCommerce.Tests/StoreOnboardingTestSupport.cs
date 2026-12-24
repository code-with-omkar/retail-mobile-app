using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Application.Services;
using QuickCommerce.Application.Validators;
using QuickCommerce.Domain;

namespace QuickCommerce.Tests;

/// <summary>In-memory stand-ins shared by the store registration, phone verification and document tests.</summary>
internal static class Onboarding
{
    public static readonly Guid OrgId = Guid.Parse("00000000-0000-0000-0000-0000000000a1");
    public static readonly Guid AdminA = Guid.Parse("00000000-0000-0000-0000-00000000aa01");
    public static readonly Guid AdminB = Guid.Parse("00000000-0000-0000-0000-00000000aa02");
    public const string Phone = "9876543210";
    public const string Token = "applicant-token-1";

    public static readonly byte[] Pdf = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34, 0x0A, 1, 2, 3];
    public static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    public static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];

    public static StoreRegistrationRequest Complete(string name = "Sai Kirana", string? account = "123456789012") => new(
        name, "12 Market Road, Pune", 18.5204, 73.8567, 5, "020 2555 0100", "Asha Patil", Phone, "Asha@Example.com",
        "abcde1234f", "27abcde1234f1z5", "FSSAI-1", "Asha Patil", account, "hdfc0001234");

    public static AuthorizationScope Scope(Guid userId, string role = "ApplicationAdmin", Guid? organizationId = null) =>
        new(userId, organizationId ?? OrgId, new HashSet<string> { role }, new HashSet<Guid>(), new HashSet<string>());

    /// <summary>Adds one document for every type the application currently needs.</summary>
    public static void AttachRequiredDocuments(StoreRegistration registration)
    {
        foreach (var type in StoreDocumentRules.Required(registration))
        {
            if (registration.Documents.Any(d => d.Type == type)) continue;
            registration.Documents.Add(new StoreRegistrationDocument { RegistrationId = registration.Id, Type = type, FileName = "f.pdf", ContentType = "application/pdf", SizeBytes = 12, StorageKey = Guid.NewGuid().ToString("N"), Sha256 = "x" });
        }
    }
}

internal sealed class FakeScopes : IAuthorizationScopeService
{
    public AuthorizationScope? Current { get; set; }
    public Task<AuthorizationScope?> ResolveAsync(CancellationToken cancellationToken = default) => Task.FromResult(Current);
    public Task<bool> HasPermissionAsync(string permissionCode, CancellationToken cancellationToken = default) => Task.FromResult(false);
    public Task<bool> CanAccessStoreAsync(Guid storeId, CancellationToken cancellationToken = default) => Task.FromResult(false);
    public Task<bool> OwnsCustomerAsync(Guid customerId, CancellationToken cancellationToken = default) => Task.FromResult(false);
    public Task<AuthorizationScope?> ResolveForUserAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(Current);
}

internal sealed class ReversibleProtector : ISensitiveDataProtector
{
    public string Protect(string value) => "enc:" + new string(value.Reverse().ToArray());
    public string Unprotect(string protectedValue) => new(protectedValue["enc:".Length..].Reverse().ToArray());
    public byte[] ProtectBytes(byte[] value) => value.Select(b => (byte)(b ^ 0x5A)).ToArray();
    public byte[] UnprotectBytes(byte[] protectedValue) => ProtectBytes(protectedValue);
}

/// <summary>Maps applicant tokens to verified phones without going through SMS.</summary>
internal sealed class FakePhones : IPhoneVerificationService
{
    public Dictionary<string, string> Tokens { get; } = new();
    public Task<StoreRegistrationResult<bool>> RequestCodeAsync(string? phone, string? ipAddress, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<StoreRegistrationResult<ApplicantSessionResponse>> VerifyAsync(string? phone, string? code, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<string?> ResolvePhoneAsync(string? token, CancellationToken cancellationToken = default) => Task.FromResult(token is not null && Tokens.TryGetValue(token, out var phone) ? phone : null);
}

internal sealed class FakeRegistrationStore : IStoreRegistrationStore
{
    public Guid? OrganizationId { get; set; } = Onboarding.OrgId;
    public bool FailApprovalSave { get; set; }
    public bool FailSave { get; set; }
    public List<StoreRegistration> Items { get; } = [];
    public List<Store> Stores { get; } = [];

    public Task<Guid?> ResolveOrganizationAsync(Guid? configuredOrganizationId, CancellationToken cancellationToken = default) => Task.FromResult(OrganizationId);
    public Task<bool> ReferenceExistsAsync(string referenceCode, CancellationToken cancellationToken = default) => Task.FromResult(Items.Any(i => i.ReferenceCode == referenceCode));
    public Task AddAsync(StoreRegistration registration, CancellationToken cancellationToken = default) { Items.Add(registration); return Task.CompletedTask; }
    public Task<StoreRegistration?> GetAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(Items.SingleOrDefault(i => i.Id == id));
    public Task<StoreRegistration?> FindLatestSelfByPhoneAsync(Guid organizationId, string ownerPhone, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.Where(i => i.OrganizationId == organizationId && i.Source == StoreRegistrationSource.Self && i.OwnerPhone == ownerPhone).OrderByDescending(i => i.CreatedAt).FirstOrDefault());
    public Task<StoreRegistration?> FindByReferenceAsync(string referenceCode, CancellationToken cancellationToken = default) => Task.FromResult(Items.SingleOrDefault(i => i.ReferenceCode == referenceCode));
    public Task<IReadOnlyList<StoreRegistration>> ListAsync(Guid organizationId, StoreRegistrationStatus? status, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StoreRegistration>>(Items.Where(i => i.OrganizationId == organizationId && (status is null || i.Status == status)).ToList());
    public Task<bool> StoreNameExistsAsync(Guid organizationId, string name, CancellationToken cancellationToken = default) => Task.FromResult(Stores.Any(s => s.OrganizationId == organizationId && s.Name == name));
    public void AddDocument(StoreRegistration registration, StoreRegistrationDocument document) => registration.Documents.Add(document);
    public void RemoveDocument(StoreRegistration registration, StoreRegistrationDocument document) => registration.Documents.Remove(document);
    public Task SaveAsync(CancellationToken cancellationToken = default) => FailSave ? throw new InvalidOperationException("save failed") : Task.CompletedTask;
    public Task<bool> TryApproveAsync(StoreRegistration registration, Store store, CancellationToken cancellationToken = default)
    {
        if (FailApprovalSave) return Task.FromResult(false);
        Stores.Add(store);
        return Task.FromResult(true);
    }
}

internal sealed class FakeDocumentStorage : IDocumentStorage
{
    public Dictionary<string, byte[]> Files { get; } = new();
    public Task SaveAsync(string key, byte[] content, CancellationToken cancellationToken = default) { Files[key] = content; return Task.CompletedTask; }
    public Task<byte[]?> ReadAsync(string key, CancellationToken cancellationToken = default) => Task.FromResult(Files.TryGetValue(key, out var bytes) ? bytes : null);
    public Task DeleteAsync(string key, CancellationToken cancellationToken = default) { Files.Remove(key); return Task.CompletedTask; }
}

internal sealed class FakeSms : ISmsSender
{
    public bool IsAvailable { get; set; } = true;
    public List<(string Phone, string Text)> Sent { get; } = [];
    public Task SendAsync(string toPhone, string text, CancellationToken cancellationToken = default) { Sent.Add((toPhone, text)); return Task.CompletedTask; }
    public string LastCode => System.Text.RegularExpressions.Regex.Match(Sent.Last().Text, @"^\d{6}").Value;
}

/// <summary>A faithful in-memory copy of the SQL store's rules: open means unverified, unexpired and under the attempt limit.</summary>
internal sealed class FakePhoneStore : IPhoneVerificationStore
{
    public List<PhoneVerification> Rows { get; } = [];

    public Task<int> CountCodesSinceAsync(string phone, DateTime sinceUtc, CancellationToken cancellationToken = default) => Task.FromResult(Rows.Count(r => r.PhoneNumber == phone && r.CreatedAt >= sinceUtc));

    public Task CreateCodeAsync(string phone, string codeHash, DateTime createdUtc, DateTime expiresUtc, string? ipAddress, CancellationToken cancellationToken = default)
    {
        foreach (var open in Rows.Where(r => r.PhoneNumber == phone && r.VerifiedAt is null && r.ExpiresAt > createdUtc)) open.ExpiresAt = createdUtc;
        Rows.Add(new PhoneVerification { PhoneNumber = phone, CodeHash = codeHash, CreatedAt = createdUtc, ExpiresAt = expiresUtc, RequestedFromIp = ipAddress });
        return Task.CompletedTask;
    }

    public Task<OpenVerificationCode?> FindOpenCodeAsync(string phone, DateTime nowUtc, int maxAttempts, CancellationToken cancellationToken = default) =>
        Task.FromResult(Rows.Where(r => r.PhoneNumber == phone && r.VerifiedAt is null && r.ExpiresAt > nowUtc && r.FailedAttempts < maxAttempts).OrderByDescending(r => r.CreatedAt).Select(r => new OpenVerificationCode(r.Id, r.CodeHash)).FirstOrDefault());

    public Task RecordFailedAttemptAsync(Guid id, CancellationToken cancellationToken = default) { Rows.Single(r => r.Id == id).FailedAttempts++; return Task.CompletedTask; }

    public Task<bool> TryCompleteAsync(Guid id, string tokenHash, DateTime nowUtc, DateTime tokenExpiresUtc, CancellationToken cancellationToken = default)
    {
        var row = Rows.Single(r => r.Id == id);
        if (row.VerifiedAt is not null || row.ExpiresAt <= nowUtc) return Task.FromResult(false);
        row.VerifiedAt = nowUtc;
        row.TokenHash = tokenHash;
        row.TokenExpiresAt = tokenExpiresUtc;
        return Task.FromResult(true);
    }

    public Task<string?> FindPhoneByTokenHashAsync(string tokenHash, DateTime nowUtc, CancellationToken cancellationToken = default) =>
        Task.FromResult(Rows.Where(r => r.TokenHash == tokenHash && r.TokenExpiresAt > nowUtc).Select(r => r.PhoneNumber).FirstOrDefault());
}

internal sealed class FakeNotifier : IStoreRegistrationNotifier
{
    public List<(string Reference, StoreRegistrationStatus Status)> Notices { get; } = [];
    public Task NotifyDecisionAsync(StoreRegistration registration, CancellationToken cancellationToken = default)
    {
        Notices.Add((registration.ReferenceCode, registration.Status));
        return Task.CompletedTask;
    }
}
