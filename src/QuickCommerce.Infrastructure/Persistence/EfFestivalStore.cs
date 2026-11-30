using System.Data;
using Microsoft.EntityFrameworkCore;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Domain;

namespace QuickCommerce.Infrastructure.Persistence;

public sealed class EfFestivalStore(QuickCommerceDbContext db) : IFestivalStore
{
    private const int Attempts = 3;

    public async Task<IReadOnlyList<Festival>> ListAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        await db.Festivals.AsNoTracking().Where(item => item.OrganizationId == organizationId).ToListAsync(cancellationToken);

    public Task<Festival?> GetAsync(Guid organizationId, Guid id, CancellationToken cancellationToken = default) =>
        db.Festivals.FirstOrDefaultAsync(item => item.Id == id && item.OrganizationId == organizationId, cancellationToken);

    public Task<Guid?> GetStoreOrganizationAsync(Guid storeId, CancellationToken cancellationToken = default) =>
        db.Stores.AsNoTracking().Where(store => store.Id == storeId && store.IsActive).Select(store => (Guid?)store.OrganizationId).SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Festival>> ListPublishedAsync(Guid organizationId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default) =>
        await db.Festivals.AsNoTracking()
            .Where(item => item.OrganizationId == organizationId && item.Status == Festival.Published && item.StartDate <= to && item.EndDate >= from)
            .OrderBy(item => item.StartDate)
            .ToListAsync(cancellationToken);

    public async Task AddAsync(Festival festival, CancellationToken cancellationToken = default)
    {
        db.Festivals.Add(festival);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<Festival?> SaveAsync(Festival festival, CancellationToken cancellationToken = default)
    {
        if (festival.Status != Festival.Published)
        {
            await db.SaveChangesAsync(cancellationToken);
            return null;
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                // Serializable: two festivals published for the same days at the same moment cannot both get through the check.
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
                var inTheWay = await db.Festivals.AsNoTracking()
                    .Where(item => item.OrganizationId == festival.OrganizationId && item.Id != festival.Id && item.Status == Festival.Published
                        && item.StartDate <= festival.EndDate && item.EndDate >= festival.StartDate)
                    .OrderBy(item => item.StartDate)
                    .FirstOrDefaultAsync(cancellationToken);
                if (inTheWay is not null)
                {
                    db.Entry(festival).State = EntityState.Detached;
                    return inTheWay;
                }

                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return null;
            }
            catch (Exception exception) when (SqlErrors.IsDeadlock(exception) && attempt < Attempts)
            {
                // The other one went first: look again.
            }
        }
    }

    public async Task DeleteAsync(Festival festival, CancellationToken cancellationToken = default)
    {
        db.Festivals.Remove(festival);
        await db.SaveChangesAsync(cancellationToken);
    }
}
