using Microsoft.EntityFrameworkCore;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Domain;

namespace QuickCommerce.Infrastructure.Persistence;

/// <summary>Dispatch settings, partner duty and delivery offers on SQL Server.</summary>
public sealed class EfDispatchStore(QuickCommerceDbContext db) : IDispatchStore
{
    public async Task<DispatchSettings> GetSettingsAsync(CancellationToken cancellationToken = default) =>
        await db.DispatchSettings.AsNoTracking().SingleOrDefaultAsync(item => item.Id == 1, cancellationToken) ?? new DispatchSettings();

    public async Task SaveSettingsAsync(DispatchSettings settings, CancellationToken cancellationToken = default)
    {
        var row = await db.DispatchSettings.SingleOrDefaultAsync(item => item.Id == 1, cancellationToken);
        if (row is null)
        {
            settings.Id = 1;
            db.DispatchSettings.Add(settings);
        }
        else
        {
            row.Enabled = settings.Enabled;
            row.MaxPartnerToStoreKm = settings.MaxPartnerToStoreKm;
            row.MaxStoreToCustomerKm = settings.MaxStoreToCustomerKm;
            row.AcceptSeconds = settings.AcceptSeconds;
            row.MaxActiveDeliveries = settings.MaxActiveDeliveries;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<PartnerDuty?> GetDutyAsync(Guid partnerId, CancellationToken cancellationToken = default) =>
        await db.PartnerDuties.AsNoTracking().SingleOrDefaultAsync(item => item.PartnerId == partnerId, cancellationToken);

    public async Task SaveDutyAsync(PartnerDuty duty, CancellationToken cancellationToken = default)
    {
        var row = await db.PartnerDuties.SingleOrDefaultAsync(item => item.PartnerId == duty.PartnerId, cancellationToken);
        if (row is null)
        {
            db.PartnerDuties.Add(new PartnerDuty { PartnerId = duty.PartnerId, OnDuty = duty.OnDuty, Latitude = duty.Latitude, Longitude = duty.Longitude, LocationAt = duty.LocationAt, UpdatedAt = duty.UpdatedAt });
        }
        else
        {
            row.OnDuty = duty.OnDuty;
            row.Latitude = duty.Latitude;
            row.Longitude = duty.Longitude;
            row.LocationAt = duty.LocationAt;
            row.UpdatedAt = duty.UpdatedAt;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> CloseStaleOffersAsync(DateTime now, CancellationToken cancellationToken = default)
    {
        var expired = await db.DeliveryOffers
            .Where(offer => offer.Outcome == OfferOutcomes.Pending && offer.ExpiresAt <= now)
            .ExecuteUpdateAsync(set => set.SetProperty(offer => offer.Outcome, OfferOutcomes.Expired).SetProperty(offer => offer.RespondedAt, now), cancellationToken);
        var withdrawn = await db.DeliveryOffers
            .Where(offer => offer.Outcome == OfferOutcomes.Pending && db.Orders.Any(order => order.Id == offer.OrderId && (order.DeliveryPartnerId != null || order.Status != OrderStatus.Ready)))
            .ExecuteUpdateAsync(set => set.SetProperty(offer => offer.Outcome, OfferOutcomes.Withdrawn).SetProperty(offer => offer.RespondedAt, now), cancellationToken);
        return expired + withdrawn;
    }

    public async Task<IReadOnlyList<WaitingOrder>> OrdersToOfferAsync(int take, CancellationToken cancellationToken = default) =>
        await (from order in db.Orders.AsNoTracking()
               join shop in db.Stores.AsNoTracking() on order.StoreId equals shop.Id
               where order.Status == OrderStatus.Ready && order.DeliveryPartnerId == null &&
                     !db.DeliveryOffers.Any(offer => offer.OrderId == order.Id && offer.Outcome == OfferOutcomes.Pending)
               orderby order.CreatedAt
               select new WaitingOrder(order.Id, shop.Id, shop.OrganizationId, shop.Latitude, shop.Longitude, order.Latitude, order.Longitude, order.CreatedAt))
            .Take(take).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> AskedAsync(Guid orderId, CancellationToken cancellationToken = default) =>
        await db.DeliveryOffers.AsNoTracking().Where(offer => offer.OrderId == orderId).Select(offer => offer.PartnerId).Distinct().ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<DispatchCandidate>> CandidatesAsync(Guid organizationId, DateTime locationSince, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        return await (from user in db.Users.AsNoTracking()
                      join duty in db.PartnerDuties.AsNoTracking() on user.Id equals duty.PartnerId
                      where user.Role == Role.DeliveryPartner && user.IsActive && user.OrganizationId == organizationId && duty.OnDuty && duty.LocationAt != null && duty.LocationAt >= locationSince
                      select new DispatchCandidate(
                          user.Id,
                          user.OrganizationId,
                          duty.Latitude,
                          duty.Longitude,
                          db.Orders.Count(order => order.DeliveryPartnerId == user.Id && (order.Status == OrderStatus.Ready || order.Status == OrderStatus.OutForDelivery)),
                          db.DeliveryOffers.Any(offer => offer.PartnerId == user.Id && offer.Outcome == OfferOutcomes.Pending && offer.ExpiresAt > now)))
            .ToListAsync(cancellationToken);
    }

    public async Task AddOfferAsync(DeliveryOffer offer, CancellationToken cancellationToken = default)
    {
        db.DeliveryOffers.Add(offer);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<(DeliveryOffer Offer, Order Order, Store Store)>> PendingForPartnerAsync(Guid partnerId, DateTime now, CancellationToken cancellationToken = default)
    {
        var rows = await (from offer in db.DeliveryOffers.AsNoTracking()
                          join order in db.Orders.AsNoTracking().Include(item => item.Items) on offer.OrderId equals order.Id
                          join shop in db.Stores.AsNoTracking() on order.StoreId equals shop.Id
                          where offer.PartnerId == partnerId && offer.Outcome == OfferOutcomes.Pending && offer.ExpiresAt > now
                          select new { offer, order, shop }).ToListAsync(cancellationToken);
        return rows.Select(row => (row.offer, row.order, row.shop)).ToArray();
    }

    public async Task<DeliveryChangeStatus?> AcceptAsync(Guid offerId, Guid partnerId, string otp, DateTime now, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var offer = await db.DeliveryOffers.SingleOrDefaultAsync(item => item.Id == offerId && item.PartnerId == partnerId && item.Outcome == OfferOutcomes.Pending && item.ExpiresAt > now, cancellationToken);
        if (offer is null) return null;

        // The first conditional update to reach the order wins: it only changes an order that is Ready and held by nobody.
        var claimed = await db.Orders
            .Where(order => order.Id == offer.OrderId && order.Status == OrderStatus.Ready && order.DeliveryPartnerId == null)
            .ExecuteUpdateAsync(set => set
                .SetProperty(order => order.DeliveryPartnerId, partnerId)
                .SetProperty(order => order.AssignedAt, now)
                .SetProperty(order => order.OtpFailures, 0)
                .SetProperty(order => order.OtpLockedUntil, (DateTime?)null), cancellationToken);
        if (claimed == 0) return null;

        await db.Orders.Where(order => order.Id == offer.OrderId && order.DeliveryOtp == null)
            .ExecuteUpdateAsync(set => set.SetProperty(order => order.DeliveryOtp, otp), cancellationToken);
        offer.Outcome = OfferOutcomes.Accepted;
        offer.RespondedAt = now;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return DeliveryChangeStatus.Succeeded;
    }

    public async Task<bool> DeclineAsync(Guid offerId, Guid partnerId, DateTime now, CancellationToken cancellationToken = default) =>
        await db.DeliveryOffers
            .Where(offer => offer.Id == offerId && offer.PartnerId == partnerId && offer.Outcome == OfferOutcomes.Pending && offer.ExpiresAt > now)
            .ExecuteUpdateAsync(set => set.SetProperty(offer => offer.Outcome, OfferOutcomes.Declined).SetProperty(offer => offer.RespondedAt, now), cancellationToken) > 0;
}
