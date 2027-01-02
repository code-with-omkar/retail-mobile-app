using QuickCommerce.Domain;

namespace QuickCommerce.Application.Interfaces;

public sealed record DispatchSettingsResponse(bool Enabled, double MaxPartnerToStoreKm, double MaxStoreToCustomerKm, int AcceptSeconds, int MaxActiveDeliveries);

public sealed record SaveDispatchSettingsRequest(bool Enabled, double MaxPartnerToStoreKm, double MaxStoreToCustomerKm, int AcceptSeconds, int MaxActiveDeliveries);

/// <param name="OnDuty">Switching on needs a position.</param>
public sealed record DutyRequest(bool OnDuty, double? Latitude = null, double? Longitude = null);

public sealed record LocationRequest(double Latitude, double Longitude);

public sealed record DutyResponse(bool OnDuty, DateTime? LocationAt);

/// <summary>An order offered to the partner. The customer's address and phone are not shared until the partner accepts.</summary>
public sealed record DeliveryOfferResponse(
    Guid OfferId,
    Guid OrderId,
    string StoreName,
    string StoreAddress,
    double PartnerToStoreKm,
    double StoreToCustomerKm,
    decimal CashToCollect,
    int ItemCount,
    DateTime PlacedAt,
    DateTime ExpiresAt);

public sealed record AcceptedOfferResponse(Guid OrderId);

/// <summary>A Ready order nobody holds yet, with where it is going.</summary>
public sealed record WaitingOrder(Guid OrderId, Guid StoreId, Guid OrganizationId, double StoreLatitude, double StoreLongitude, double Latitude, double Longitude, DateTime ReadyAt);

/// <summary>An on-duty partner with a recent position, and how many orders they carry now.</summary>
public sealed record DispatchCandidate(Guid PartnerId, Guid OrganizationId, double Latitude, double Longitude, int Active, bool HasPendingOffer);

public enum DispatchStatus { Succeeded, Forbidden, Invalid, NotFound, Gone }

public sealed record DispatchResult<T>(DispatchStatus Status, T? Value = default, string? Message = null)
{
    public static DispatchResult<T> Ok(T value) => new(DispatchStatus.Succeeded, value);
    public static DispatchResult<T> Fail(DispatchStatus status, string message) => new(status, default, message);
}

public interface IDispatchStore
{
    Task<DispatchSettings> GetSettingsAsync(CancellationToken cancellationToken = default);
    Task SaveSettingsAsync(DispatchSettings settings, CancellationToken cancellationToken = default);

    Task<PartnerDuty?> GetDutyAsync(Guid partnerId, CancellationToken cancellationToken = default);
    Task SaveDutyAsync(PartnerDuty duty, CancellationToken cancellationToken = default);

    /// <summary>Marks offers that ran out of time as expired, and offers whose order was taken or is no longer ready as withdrawn. Returns how many changed.</summary>
    Task<int> CloseStaleOffersAsync(DateTime now, CancellationToken cancellationToken = default);

    /// <summary>Ready orders that no partner holds and no offer is waiting on, oldest first.</summary>
    Task<IReadOnlyList<WaitingOrder>> OrdersToOfferAsync(int take, CancellationToken cancellationToken = default);

    /// <summary>Partners already asked about the order (whatever they answered).</summary>
    Task<IReadOnlyList<Guid>> AskedAsync(Guid orderId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DispatchCandidate>> CandidatesAsync(Guid organizationId, DateTime locationSince, CancellationToken cancellationToken = default);

    Task AddOfferAsync(DeliveryOffer offer, CancellationToken cancellationToken = default);

    /// <summary>The partner's offers still waiting, with the order and store they are about.</summary>
    Task<IReadOnlyList<(DeliveryOffer Offer, Order Order, Store Store)>> PendingForPartnerAsync(Guid partnerId, DateTime now, CancellationToken cancellationToken = default);

    /// <summary>Accepts the partner's waiting offer and gives them the order, all or nothing. Gone when the offer ran out, was answered, or the order was taken.</summary>
    Task<DeliveryChangeStatus?> AcceptAsync(Guid offerId, Guid partnerId, string otp, DateTime now, CancellationToken cancellationToken = default);

    Task<bool> DeclineAsync(Guid offerId, Guid partnerId, DateTime now, CancellationToken cancellationToken = default);
}

public interface IDispatchService
{
    Task<DispatchResult<DispatchSettingsResponse>> GetSettingsAsync(CancellationToken cancellationToken = default);
    Task<DispatchResult<DispatchSettingsResponse>> SaveSettingsAsync(SaveDispatchSettingsRequest request, CancellationToken cancellationToken = default);

    Task<DispatchResult<DutyResponse>> GetDutyAsync(CancellationToken cancellationToken = default);
    Task<DispatchResult<DutyResponse>> SetDutyAsync(DutyRequest request, CancellationToken cancellationToken = default);
    Task<DispatchResult<DutyResponse>> UpdateLocationAsync(LocationRequest request, CancellationToken cancellationToken = default);

    Task<DispatchResult<IReadOnlyList<DeliveryOfferResponse>>> MyOffersAsync(CancellationToken cancellationToken = default);
    Task<DispatchResult<AcceptedOfferResponse>> AcceptAsync(Guid offerId, CancellationToken cancellationToken = default);
    Task<DispatchResult<DutyResponse>> DeclineAsync(Guid offerId, CancellationToken cancellationToken = default);

    /// <summary>One round of dispatch: closes stale offers and asks the nearest free partner about each waiting order. Called every few seconds.</summary>
    Task<int> RunAsync(CancellationToken cancellationToken = default);
}
