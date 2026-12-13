using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Domain;

namespace QuickCommerce.Infrastructure.Persistence;

/// <summary>Referrals on SQL Server.</summary>
public sealed class EfReferralStore(QuickCommerceDbContext db) : IReferralStore
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public Task<ReferralSettings?> GetSettingsAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        db.ReferralSettings.AsNoTracking().SingleOrDefaultAsync(item => item.OrganizationId == organizationId, cancellationToken);

    public async Task SaveSettingsAsync(ReferralSettings settings, CancellationToken cancellationToken = default)
    {
        var row = await db.ReferralSettings.SingleOrDefaultAsync(item => item.OrganizationId == settings.OrganizationId, cancellationToken);
        if (row is null)
        {
            db.ReferralSettings.Add(settings);
        }
        else
        {
            row.IsEnabled = settings.IsEnabled;
            row.FriendAmount = settings.FriendAmount;
            row.ReferrerAmount = settings.ReferrerAmount;
            row.MinOrder = settings.MinOrder;
            row.ValidDays = settings.ValidDays;
            row.UpdatedAt = settings.UpdatedAt;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<string> GetOrCreateCodeAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (await db.Users.AsNoTracking().Where(user => user.Id == userId).Select(user => user.ReferralCode).SingleOrDefaultAsync(cancellationToken) is { } existing)
        {
            return existing;
        }

        for (var attempt = 0; attempt < 8; attempt++)
        {
            var chars = new char[6];
            for (var i = 0; i < chars.Length; i++)
            {
                chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
            }

            var code = "QC" + new string(chars);
            try
            {
                // Only fills a code that is still empty, so two taps at once keep the first code.
                await db.Users.Where(user => user.Id == userId && user.ReferralCode == null).ExecuteUpdateAsync(set => set.SetProperty(user => user.ReferralCode, code), cancellationToken);
                return await db.Users.AsNoTracking().Where(user => user.Id == userId).Select(user => user.ReferralCode!).SingleAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
            {
                // Someone else has that code: try another.
            }
            catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number is 2601 or 2627)
            {
            }
        }

        throw new InvalidOperationException("Could not make a referral code.");
    }

    public Task<Guid?> FindUserIdByCodeAsync(Guid organizationId, string code, CancellationToken cancellationToken = default) =>
        db.Users.AsNoTracking().Where(user => user.OrganizationId == organizationId && user.ReferralCode == code && user.IsActive && user.Role == Role.Customer)
            .Select(user => (Guid?)user.Id).SingleOrDefaultAsync(cancellationToken);

    public Task<Referral?> GetByReferredAsync(Guid userId, CancellationToken cancellationToken = default) =>
        db.Referrals.AsNoTracking().SingleOrDefaultAsync(item => item.ReferredUserId == userId, cancellationToken);

    public async Task<IReadOnlyList<Referral>> ListByReferrerAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await db.Referrals.AsNoTracking().Where(item => item.ReferrerUserId == userId).ToListAsync(cancellationToken);

    public async Task<bool> AddAsync(Referral referral, Coupon friendCoupon, CancellationToken cancellationToken = default)
    {
        db.Coupons.Add(friendCoupon);
        db.Referrals.Add(referral);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        {
            db.Entry(friendCoupon).State = EntityState.Detached;
            db.Entry(referral).State = EntityState.Detached;
            return false;
        }
    }

    public async Task<bool> RewardAsync(Guid referralId, Coupon referrerCoupon, DateTime now, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // One conditional update decides who gives the reward, so two deliveries at once give one coupon.
            var claimed = await db.Referrals.Where(item => item.Id == referralId && item.RewardedAt == null)
                .ExecuteUpdateAsync(set => set.SetProperty(item => item.RewardedAt, now).SetProperty(item => item.ReferrerCouponId, referrerCoupon.Id), cancellationToken);
            if (claimed == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return false;
            }

            db.Coupons.Add(referrerCoupon);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        {
            await transaction.RollbackAsync(cancellationToken);
            db.Entry(referrerCoupon).State = EntityState.Detached;
            return false;
        }
    }

    public async Task<IReadOnlyList<Coupon>> ListCouponsAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await db.Coupons.AsNoTracking().Where(item => item.OwnerUserId == userId).OrderByDescending(item => item.CreatedAt).ToListAsync(cancellationToken);
}
