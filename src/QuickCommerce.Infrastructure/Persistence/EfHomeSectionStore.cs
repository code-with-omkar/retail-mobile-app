using Microsoft.EntityFrameworkCore;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Domain;

namespace QuickCommerce.Infrastructure.Persistence;

/// <summary>Home section settings on SQL Server: one layout for the whole app (rows with no store).</summary>
public sealed class EfHomeSectionStore(QuickCommerceDbContext db) : IHomeSectionStore
{
    public async Task<IReadOnlyList<HomeSection>> ListAsync(CancellationToken cancellationToken = default) =>
        await db.HomeSections.AsNoTracking().Where(item => item.StoreId == null).OrderBy(item => item.SortOrder).ToListAsync(cancellationToken);

    public async Task ReplaceAsync(IReadOnlyList<HomeSection> sections, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.HomeSections.Where(item => item.StoreId == null).ExecuteDeleteAsync(cancellationToken);
        db.HomeSections.AddRange(sections);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> OfferTitlesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default) =>
        ids.Count == 0 ? new Dictionary<Guid, string>() : await db.Campaigns.AsNoTracking().Where(item => ids.Contains(item.Id) && item.RemovedAt == null).ToDictionaryAsync(item => item.Id, item => item.TitleEn, cancellationToken);
}
