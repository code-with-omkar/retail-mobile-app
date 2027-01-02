using QuickCommerce.Application.Interfaces;
using QuickCommerce.Domain;

namespace QuickCommerce.Application.Services;

/// <summary>
/// Offers each ready order to the nearest free on-duty partner, then the next, until someone accepts. Pure rules: the store holds the data.
/// Switched off by default: until an administrator turns it on, nothing is offered and stores assign by name.
/// </summary>
public sealed class DispatchService(IDispatchStore store, ICurrentUserContextResolver contextResolver, TimeProvider time, IDeliveryAlerts? alerts = null) : IDispatchService
{
    /// <summary>A position older than this is not used: the partner may have gone offline.</summary>
    public static readonly TimeSpan LocationFresh = TimeSpan.FromMinutes(5);

    public const double MaxKm = 100;

    private static DispatchSettingsResponse Show(DispatchSettings s) => new(s.Enabled, s.MaxPartnerToStoreKm, s.MaxStoreToCustomerKm, s.AcceptSeconds, s.MaxActiveDeliveries);

    private async Task<bool> IsAdminAsync(CancellationToken cancellationToken)
    {
        var context = await contextResolver.ResolveAsync(cancellationToken);
        return context is { Role: Role.Admin or Role.ApplicationAdmin };
    }

    private async Task<Guid?> PartnerAsync(CancellationToken cancellationToken)
    {
        var context = await contextResolver.ResolveAsync(cancellationToken);
        return context is { Role: Role.DeliveryPartner } ? context.UserId : null;
    }

    public async Task<DispatchResult<DispatchSettingsResponse>> GetSettingsAsync(CancellationToken cancellationToken = default) =>
        await IsAdminAsync(cancellationToken)
            ? DispatchResult<DispatchSettingsResponse>.Ok(Show(await store.GetSettingsAsync(cancellationToken)))
            : DispatchResult<DispatchSettingsResponse>.Fail(DispatchStatus.Forbidden, "Only administrators can see delivery dispatch settings.");

    public async Task<DispatchResult<DispatchSettingsResponse>> SaveSettingsAsync(SaveDispatchSettingsRequest request, CancellationToken cancellationToken = default)
    {
        if (!await IsAdminAsync(cancellationToken)) return DispatchResult<DispatchSettingsResponse>.Fail(DispatchStatus.Forbidden, "Only administrators can change delivery dispatch settings.");
        if (request.MaxPartnerToStoreKm is <= 0 or > MaxKm || double.IsNaN(request.MaxPartnerToStoreKm)) return DispatchResult<DispatchSettingsResponse>.Fail(DispatchStatus.Invalid, "Partner to store distance must be between 0 and 100 km.");
        if (request.MaxStoreToCustomerKm is <= 0 or > MaxKm || double.IsNaN(request.MaxStoreToCustomerKm)) return DispatchResult<DispatchSettingsResponse>.Fail(DispatchStatus.Invalid, "Store to customer distance must be between 0 and 100 km.");
        if (request.AcceptSeconds is < 10 or > 600) return DispatchResult<DispatchSettingsResponse>.Fail(DispatchStatus.Invalid, "Time to accept must be between 10 and 600 seconds.");
        if (request.MaxActiveDeliveries is < 1 or > 20) return DispatchResult<DispatchSettingsResponse>.Fail(DispatchStatus.Invalid, "Orders at a time must be between 1 and 20.");
        var settings = new DispatchSettings
        {
            Enabled = request.Enabled,
            MaxPartnerToStoreKm = request.MaxPartnerToStoreKm,
            MaxStoreToCustomerKm = request.MaxStoreToCustomerKm,
            AcceptSeconds = request.AcceptSeconds,
            MaxActiveDeliveries = request.MaxActiveDeliveries
        };
        await store.SaveSettingsAsync(settings, cancellationToken);
        return DispatchResult<DispatchSettingsResponse>.Ok(Show(settings));
    }

    public async Task<DispatchResult<DutyResponse>> GetDutyAsync(CancellationToken cancellationToken = default)
    {
        if (await PartnerAsync(cancellationToken) is not { } partner) return DispatchResult<DutyResponse>.Fail(DispatchStatus.Forbidden, "Only a delivery partner has a duty status.");
        var duty = await store.GetDutyAsync(partner, cancellationToken);
        return DispatchResult<DutyResponse>.Ok(new DutyResponse(duty?.OnDuty ?? false, duty?.LocationAt));
    }

    private static bool ValidPosition(double? latitude, double? longitude) =>
        latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180 && !(latitude == 0 && longitude == 0);

    public async Task<DispatchResult<DutyResponse>> SetDutyAsync(DutyRequest request, CancellationToken cancellationToken = default)
    {
        if (await PartnerAsync(cancellationToken) is not { } partner) return DispatchResult<DutyResponse>.Fail(DispatchStatus.Forbidden, "Only a delivery partner has a duty status.");
        var now = time.GetUtcNow().UtcDateTime;
        var duty = await store.GetDutyAsync(partner, cancellationToken) ?? new PartnerDuty { PartnerId = partner };
        if (request.OnDuty)
        {
            if (!ValidPosition(request.Latitude, request.Longitude)) return DispatchResult<DutyResponse>.Fail(DispatchStatus.Invalid, "Turn on location to go on duty.");
            duty.Latitude = request.Latitude!.Value;
            duty.Longitude = request.Longitude!.Value;
            duty.LocationAt = now;
        }

        duty.OnDuty = request.OnDuty;
        duty.UpdatedAt = now;
        await store.SaveDutyAsync(duty, cancellationToken);
        return DispatchResult<DutyResponse>.Ok(new DutyResponse(duty.OnDuty, duty.LocationAt));
    }

    public async Task<DispatchResult<DutyResponse>> UpdateLocationAsync(LocationRequest request, CancellationToken cancellationToken = default)
    {
        if (await PartnerAsync(cancellationToken) is not { } partner) return DispatchResult<DutyResponse>.Fail(DispatchStatus.Forbidden, "Only a delivery partner has a duty status.");
        if (!ValidPosition(request.Latitude, request.Longitude)) return DispatchResult<DutyResponse>.Fail(DispatchStatus.Invalid, "That position is not valid.");
        var duty = await store.GetDutyAsync(partner, cancellationToken);
        if (duty is null || !duty.OnDuty) return DispatchResult<DutyResponse>.Ok(new DutyResponse(false, duty?.LocationAt));
        var now = time.GetUtcNow().UtcDateTime;
        duty.Latitude = request.Latitude;
        duty.Longitude = request.Longitude;
        duty.LocationAt = now;
        duty.UpdatedAt = now;
        await store.SaveDutyAsync(duty, cancellationToken);
        return DispatchResult<DutyResponse>.Ok(new DutyResponse(true, now));
    }

    public async Task<DispatchResult<IReadOnlyList<DeliveryOfferResponse>>> MyOffersAsync(CancellationToken cancellationToken = default)
    {
        if (await PartnerAsync(cancellationToken) is not { } partner) return DispatchResult<IReadOnlyList<DeliveryOfferResponse>>.Fail(DispatchStatus.Forbidden, "Only a delivery partner has offers.");
        var rows = await store.PendingForPartnerAsync(partner, time.GetUtcNow().UtcDateTime, cancellationToken);
        IReadOnlyList<DeliveryOfferResponse> list = rows
            .OrderBy(row => row.Offer.ExpiresAt)
            .Select(row => new DeliveryOfferResponse(
                row.Offer.Id,
                row.Order.Id,
                row.Store.Name,
                row.Store.Address,
                Math.Round(row.Offer.PartnerToStoreKm, 1),
                Math.Round(row.Offer.StoreToCustomerKm, 1),
                DeliveryRules.CashToCollect(row.Order),
                row.Order.Items.Sum(item => item.Quantity),
                row.Order.CreatedAt,
                row.Offer.ExpiresAt))
            .ToArray();
        return DispatchResult<IReadOnlyList<DeliveryOfferResponse>>.Ok(list);
    }

    public async Task<DispatchResult<AcceptedOfferResponse>> AcceptAsync(Guid offerId, CancellationToken cancellationToken = default)
    {
        if (await PartnerAsync(cancellationToken) is not { } partner) return DispatchResult<AcceptedOfferResponse>.Fail(DispatchStatus.Forbidden, "Only a delivery partner can accept an offer.");
        var now = time.GetUtcNow().UtcDateTime;
        var offers = await store.PendingForPartnerAsync(partner, now, cancellationToken);
        var offer = offers.FirstOrDefault(row => row.Offer.Id == offerId);
        if (offer.Offer is null) return DispatchResult<AcceptedOfferResponse>.Fail(DispatchStatus.Gone, "This offer is no longer available.");
        var change = await store.AcceptAsync(offerId, partner, DeliveryRules.NewOtp(), now, cancellationToken);
        return change is DeliveryChangeStatus.Succeeded or DeliveryChangeStatus.Unchanged
            ? DispatchResult<AcceptedOfferResponse>.Ok(new AcceptedOfferResponse(offer.Order.Id))
            : DispatchResult<AcceptedOfferResponse>.Fail(DispatchStatus.Gone, "This order was already taken or the time ran out.");
    }

    public async Task<DispatchResult<DutyResponse>> DeclineAsync(Guid offerId, CancellationToken cancellationToken = default)
    {
        if (await PartnerAsync(cancellationToken) is not { } partner) return DispatchResult<DutyResponse>.Fail(DispatchStatus.Forbidden, "Only a delivery partner can decline an offer.");
        var declined = await store.DeclineAsync(offerId, partner, time.GetUtcNow().UtcDateTime, cancellationToken);
        return declined
            ? DispatchResult<DutyResponse>.Ok(new DutyResponse(true, null))
            : DispatchResult<DutyResponse>.Fail(DispatchStatus.Gone, "This offer is no longer available.");
    }

    public async Task<int> RunAsync(CancellationToken cancellationToken = default)
    {
        var settings = await store.GetSettingsAsync(cancellationToken);
        var now = time.GetUtcNow().UtcDateTime;
        await store.CloseStaleOffersAsync(now, cancellationToken);
        if (!settings.Enabled) return 0;

        var offered = 0;
        var candidatesByOrganization = new Dictionary<Guid, IReadOnlyList<DispatchCandidate>>();
        var takenNow = new HashSet<Guid>();
        foreach (var order in await store.OrdersToOfferAsync(50, cancellationToken))
        {
            var toCustomer = StoreSelectionService.DistanceKm(order.StoreLatitude, order.StoreLongitude, order.Latitude, order.Longitude);
            if (toCustomer > settings.MaxStoreToCustomerKm) continue;
            if (!candidatesByOrganization.TryGetValue(order.OrganizationId, out var candidates))
            {
                candidates = await store.CandidatesAsync(order.OrganizationId, now - LocationFresh, cancellationToken);
                candidatesByOrganization[order.OrganizationId] = candidates;
            }

            var asked = (await store.AskedAsync(order.OrderId, cancellationToken)).ToHashSet();
            var pick = candidates
                .Where(c => !asked.Contains(c.PartnerId) && !c.HasPendingOffer && !takenNow.Contains(c.PartnerId) && c.Active < settings.MaxActiveDeliveries)
                .Select(c => (Candidate: c, Km: StoreSelectionService.DistanceKm(c.Latitude, c.Longitude, order.StoreLatitude, order.StoreLongitude)))
                .Where(x => x.Km <= settings.MaxPartnerToStoreKm)
                .OrderBy(x => x.Km)
                .Cast<(DispatchCandidate Candidate, double Km)?>()
                .FirstOrDefault();
            if (pick is null) continue;

            await store.AddOfferAsync(new DeliveryOffer
            {
                OrderId = order.OrderId,
                PartnerId = pick.Value.Candidate.PartnerId,
                SentAt = now,
                ExpiresAt = now.AddSeconds(settings.AcceptSeconds),
                PartnerToStoreKm = pick.Value.Km,
                StoreToCustomerKm = toCustomer
            }, cancellationToken);
            takenNow.Add(pick.Value.Candidate.PartnerId);
            alerts?.Offered(pick.Value.Candidate.PartnerId, order.OrderId);
            offered++;
        }

        return offered;
    }
}
