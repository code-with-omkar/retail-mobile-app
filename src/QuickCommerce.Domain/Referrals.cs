namespace QuickCommerce.Domain;

/// <summary>
/// What a referral gives, set by an administrator for the organisation. Both people get a personal coupon: the friend when they enter
/// the code, the referrer once that friend's first order is delivered. With no row yet, referrals are switched off.
/// </summary>
public sealed class ReferralSettings
{
	public Guid OrganizationId { get; set; }
	public bool IsEnabled { get; set; }

	/// <summary>Rupees off for the friend who entered a code.</summary>
	public decimal FriendAmount { get; set; }

	/// <summary>Rupees off for the person whose code it was.</summary>
	public decimal ReferrerAmount { get; set; }

	/// <summary>The product total an order needs for either coupon. 0 means no minimum.</summary>
	public decimal MinOrder { get; set; }

	/// <summary>How many days each coupon lasts from the day it is given.</summary>
	public int ValidDays { get; set; } = 30;
	public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>One customer bringing in another. A customer can be brought in once.</summary>
public sealed class Referral
{
	public Guid Id { get; set; } = Guid.NewGuid();
	public Guid OrganizationId { get; set; }
	public Guid ReferrerUserId { get; set; }
	public Guid ReferredUserId { get; set; }
	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

	/// <summary>The friend's coupon, given when the code was entered.</summary>
	public Guid? FriendCouponId { get; set; }

	/// <summary>Set when the friend's first order was delivered and the referrer's coupon was given; null until then.</summary>
	public DateTime? RewardedAt { get; set; }
	public Guid? ReferrerCouponId { get; set; }
}
