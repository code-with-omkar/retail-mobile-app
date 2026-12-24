using Microsoft.EntityFrameworkCore;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Domain;

namespace QuickCommerce.Infrastructure.Persistence;

public sealed class EfPhoneVerificationStore(QuickCommerceDbContext db) : IPhoneVerificationStore
{
    public Task<int> CountCodesSinceAsync(string phone, DateTime sinceUtc, CancellationToken cancellationToken = default) =>
        db.PhoneVerifications.CountAsync(code => code.PhoneNumber == phone && code.CreatedAt >= sinceUtc, cancellationToken);

    public async Task CreateCodeAsync(string phone, string codeHash, DateTime createdUtc, DateTime expiresUtc, string? ipAddress, CancellationToken cancellationToken = default)
    {
        await db.PhoneVerifications.Where(code => code.PhoneNumber == phone && code.VerifiedAt == null && code.ExpiresAt > createdUtc)
            .ExecuteUpdateAsync(set => set.SetProperty(code => code.ExpiresAt, createdUtc), cancellationToken);
        db.PhoneVerifications.Add(new PhoneVerification { PhoneNumber = phone, CodeHash = codeHash, CreatedAt = createdUtc, ExpiresAt = expiresUtc, RequestedFromIp = ipAddress });
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<OpenVerificationCode?> FindOpenCodeAsync(string phone, DateTime nowUtc, int maxAttempts, CancellationToken cancellationToken = default) =>
        db.PhoneVerifications.AsNoTracking()
            .Where(code => code.PhoneNumber == phone && code.VerifiedAt == null && code.ExpiresAt > nowUtc && code.FailedAttempts < maxAttempts)
            .OrderByDescending(code => code.CreatedAt)
            .Select(code => new OpenVerificationCode(code.Id, code.CodeHash))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task RecordFailedAttemptAsync(Guid id, CancellationToken cancellationToken = default) =>
        await db.PhoneVerifications.Where(code => code.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(code => code.FailedAttempts, code => code.FailedAttempts + 1), cancellationToken);

    public async Task<bool> TryCompleteAsync(Guid id, string tokenHash, DateTime nowUtc, DateTime tokenExpiresUtc, CancellationToken cancellationToken = default) =>
        await db.PhoneVerifications.Where(code => code.Id == id && code.VerifiedAt == null && code.ExpiresAt > nowUtc)
            .ExecuteUpdateAsync(set => set.SetProperty(code => code.VerifiedAt, nowUtc).SetProperty(code => code.TokenHash, tokenHash).SetProperty(code => code.TokenExpiresAt, tokenExpiresUtc), cancellationToken) == 1;

    public Task<string?> FindPhoneByTokenHashAsync(string tokenHash, DateTime nowUtc, CancellationToken cancellationToken = default) =>
        db.PhoneVerifications.AsNoTracking()
            .Where(code => code.TokenHash == tokenHash && code.TokenExpiresAt > nowUtc)
            .Select(code => (string?)code.PhoneNumber)
            .FirstOrDefaultAsync(cancellationToken);
}
