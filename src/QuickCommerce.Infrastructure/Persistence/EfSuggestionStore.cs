using Microsoft.EntityFrameworkCore;
using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Domain;

namespace QuickCommerce.Infrastructure.Persistence;

/// <summary>The suggestion box on SQL Server.</summary>
public sealed class EfSuggestionStore(QuickCommerceDbContext db) : ISuggestionStore
{
    public async Task AddAsync(Suggestion suggestion, CancellationToken cancellationToken = default)
    {
        db.Suggestions.Add(suggestion);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<int> CountSinceAsync(Guid userId, DateTime since, CancellationToken cancellationToken = default) =>
        db.Suggestions.CountAsync(item => item.UserId == userId && item.CreatedAt > since, cancellationToken);

    public async Task<PagedResult<SuggestionDto>> ListAsync(Guid organizationId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = db.Suggestions.AsNoTracking().Where(item => item.OrganizationId == organizationId);
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(item => item.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize)
            .Join(db.Users, item => item.UserId, user => user.Id, (item, user) => new { item.Id, item.Text, item.CreatedAt, user.DisplayName, user.PhoneNumber })
            .ToListAsync(cancellationToken);
        var items = rows.OrderByDescending(row => row.CreatedAt)
            .Select(row => new SuggestionDto(row.Id, row.Text, DateTime.SpecifyKind(row.CreatedAt, DateTimeKind.Utc), row.DisplayName, row.PhoneNumber))
            .ToList();
        return new(items, page, pageSize, total);
    }
}
