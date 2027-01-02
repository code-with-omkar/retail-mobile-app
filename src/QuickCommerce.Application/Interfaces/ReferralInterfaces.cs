using QuickCommerce.Domain;

namespace QuickCommerce.Application.Interfaces;

/// <summary>What a referral gives, as the administrator sets it and as the app shows it.</summary>
public sealed record ReferralSettingsDto(bool IsEnabled, decimal FriendAmount, decimal ReferrerAmount, decimal MinOrder, int ValidDays);

/// <summary>One of the customer's referral coupons. <paramref name="Status"/> is Available, Used or Expired; <paramref name="Reason"/> is Welcome (given for entering a friend's code) or Friend (given when a friend's first order was delivered).</summary>
public sealed record ReferralCouponDto(string Code, decimal Amount, decimal MinOrder, DateTime? EndsAt, string Status, string Reason);

/// <summary>The customer's referral page.</summary>
/// <param name="Code">The code to share. Null while referrals are switched off.</param>
/// <param name="Invited">Friends who entered the code.</param>
/// <param name="Rewarded">Of those, friends whose first order was delivered (each gave a coupon).</param>
/// <param name="CanEnterCode">Whether this customer may still enter a friend's code: referrals are on, nobody brought them in yet and they have no order.</param>
public sealed record ReferralSummary(string? Code, ReferralSettingsDto Settings, int Invited, int Rewarded, bool CanEnterCode, IReadOnlyList<ReferralCouponDto> Coupons);

public sealed record ApplyReferralRequest(string? Code);

/// <summary>The coupon a friend got for entering a code.</summary>
public sealed record ApplyReferralResult(string CouponCode, decimal Amount, decimal MinOrder, DateTime EndsAt);

public interface IReferralStore
{
    Task<ReferralSettings?> GetSettingsAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task SaveSettingsAsync(ReferralSettings settings, CancellationToken cancellationToken = default);

    /// <summary>The customer's code, made the first time it is asked for.</summary>
    Task<string> GetOrCreateCodeAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>The customer in the organisation who owns this code, or null.</summary>
    Task<Guid?> FindUserIdByCodeAsync(Guid organizationId, string code, CancellationToken cancellationToken = default);

    /// <summary>How this customer was brought in, or null.</summary>
    Task<Referral?> GetByReferredAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Referral>> ListByReferrerAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Saves the referral with the friend's coupon together; false when the friend was already brought in or the coupon code is taken.</summary>
    Task<bool> AddAsync(Referral referral, Coupon friendCoupon, CancellationToken cancellationToken = default);

    /// <summary>Gives the referrer's coupon for a referral, once: false when it was already given.</summary>
    Task<bool> RewardAsync(Guid referralId, Coupon referrerCoupon, DateTime now, CancellationToken cancellationToken = default);

    /// <summary>The customer's personal coupons, newest first.</summary>
    Task<IReadOnlyList<Coupon>> ListCouponsAsync(Guid userId, CancellationToken cancellationToken = default);
}

public enum ReferralStatus { Succeeded, Forbidden, NotFound, Invalid, Conflict }

public sealed record ReferralResult<T>(ReferralStatus Status, T? Value = default, string? Message = null);

/// <summary>Told when an order is delivered, so the referrer of a first order is rewarded.</summary>
public interface IReferralRewards
{
    Task OrderDeliveredAsync(Guid customerUserId, CancellationToken cancellationToken = default);
}

public interface IReferralService : IReferralRewards
{
    /// <summary>The signed-in customer's referral page.</summary>
    Task<ReferralResult<ReferralSummary>> MineAsync(CancellationToken cancellationToken = default);

    /// <summary>The signed-in customer enters a friend's code and gets their coupon.</summary>
    Task<ReferralResult<ApplyReferralResult>> ApplyAsync(string? code, CancellationToken cancellationToken = default);

    /// <summary>Administrators only.</summary>
    Task<ReferralResult<ReferralSettingsDto>> GetSettingsAsync(CancellationToken cancellationToken = default);

    Task<ReferralResult<ReferralSettingsDto>> SaveSettingsAsync(ReferralSettingsDto request, CancellationToken cancellationToken = default);
}
