namespace QuickCommerce.Domain;

/// <summary>
/// How ready orders are offered to delivery partners automatically. One row for the whole business. While it is off (the default) nothing is offered
/// and stores give orders to partners by name, as before.
/// </summary>
public sealed class DispatchSettings
{
	public int Id { get; set; } = 1;
	public bool Enabled { get; set; }

	/// <summary>A partner farther than this from the store (straight line) is not offered the order.</summary>
	public double MaxPartnerToStoreKm { get; set; } = 5;

	/// <summary>An order whose address is farther than this from its store is not offered; the store gives it to a partner by name.</summary>
	public double MaxStoreToCustomerKm { get; set; } = 8;

	/// <summary>How long the partner has to accept before the next one is asked.</summary>
	public int AcceptSeconds { get; set; } = 45;

	/// <summary>A partner already carrying this many orders is not offered another.</summary>
	public int MaxActiveDeliveries { get; set; } = 3;
}

/// <summary>Whether a partner is on duty and where their phone last was. One row per partner, replaced on every update; no route is kept.</summary>
public sealed class PartnerDuty
{
	public Guid PartnerId { get; set; }
	public bool OnDuty { get; set; }
	public double Latitude { get; set; }
	public double Longitude { get; set; }
	public DateTime? LocationAt { get; set; }
	public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public static class OfferOutcomes
{
	public const string Pending = "pending";
	public const string Accepted = "accepted";
	public const string Declined = "declined";
	public const string Expired = "expired";

	/// <summary>The order was given to someone else (or stopped being ready) while the offer was waiting.</summary>
	public const string Withdrawn = "withdrawn";
}

/// <summary>One ready order offered to one partner. Kept so the next nearest partner is asked, and nobody is asked twice.</summary>
public sealed class DeliveryOffer
{
	public Guid Id { get; set; } = Guid.NewGuid();
	public Guid OrderId { get; set; }
	public Guid PartnerId { get; set; }
	public DateTime SentAt { get; set; }
	public DateTime ExpiresAt { get; set; }
	public DateTime? RespondedAt { get; set; }
	public string Outcome { get; set; } = OfferOutcomes.Pending;
	public double PartnerToStoreKm { get; set; }
	public double StoreToCustomerKm { get; set; }
}
