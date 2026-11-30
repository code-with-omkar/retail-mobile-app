using Microsoft.EntityFrameworkCore;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Domain;

namespace QuickCommerce.Infrastructure.Persistence;

public sealed class EfPushStore(QuickCommerceDbContext db) : IPushStore
{
    public async Task SaveDeviceAsync(Guid userId, string token, string app, string language, DateTime now, int keep, CancellationToken cancellationToken = default)
    {
        for (var attempt = 1; ; attempt++)
        {
            var device = await db.DeviceTokens.SingleOrDefaultAsync(item => item.Token == token, cancellationToken);
            if (device is null)
            {
                db.DeviceTokens.Add(device = new DeviceToken { UserId = userId, Token = token, App = app, CreatedAt = now });
            }

            (device.UserId, device.App, device.Language, device.UpdatedAt) = (userId, app, language, now);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                break;
            }
            catch (DbUpdateException) when (attempt < 3)
            {
                // The same phone registered twice at once: read the row the other request wrote.
                db.ChangeTracker.Clear();
            }
        }

        var old = await db.DeviceTokens.Where(item => item.UserId == userId && item.App == app)
            .OrderByDescending(item => item.UpdatedAt).ThenBy(item => item.Id).Skip(keep).Select(item => item.Id).ToListAsync(cancellationToken);
        if (old.Count > 0)
        {
            await db.DeviceTokens.Where(item => old.Contains(item.Id)).ExecuteDeleteAsync(cancellationToken);
        }
    }

    public Task RemoveDeviceAsync(Guid userId, string token, CancellationToken cancellationToken = default) =>
        db.DeviceTokens.Where(item => item.UserId == userId && item.Token == token).ExecuteDeleteAsync(cancellationToken);

    public Task RemoveDeadAsync(IReadOnlyCollection<string> tokens, CancellationToken cancellationToken = default) =>
        db.DeviceTokens.Where(item => tokens.Contains(item.Token)).ExecuteDeleteAsync(cancellationToken);

    public async Task<IReadOnlyList<DeviceToken>> DevicesAsync(Guid userId, string app, CancellationToken cancellationToken = default) =>
        await db.DeviceTokens.AsNoTracking().Where(item => item.UserId == userId && item.App == app && item.User.IsActive).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PendingPush>> ClaimAsync(DateTime since, DateTime now, int take, CancellationToken cancellationToken = default)
    {
        var due = await db.Notifications.AsNoTracking()
            .Where(item => item.PushedAt == null && item.CreatedAt >= since)
            .OrderBy(item => item.CreatedAt).Take(take).Select(item => item.Id).ToListAsync(cancellationToken);
        var mine = new List<Guid>(due.Count);
        foreach (var id in due)
        {
            if (await db.Notifications.Where(item => item.Id == id && item.PushedAt == null).ExecuteUpdateAsync(set => set.SetProperty(item => item.PushedAt, now), cancellationToken) == 1)
            {
                mine.Add(id);
            }
        }

        if (mine.Count == 0)
        {
            return [];
        }

        var rows = await db.Notifications.AsNoTracking().Include(item => item.Campaign).Include(item => item.Customer)
            .Where(item => mine.Contains(item.Id)).OrderBy(item => item.CreatedAt).ToListAsync(cancellationToken);
        return rows.Select(item => new PendingPush(item, item.Customer.UserId)).ToArray();
    }

    public Task ReleaseAsync(Guid notificationId, CancellationToken cancellationToken = default) =>
        db.Notifications.Where(item => item.Id == notificationId).ExecuteUpdateAsync(set => set.SetProperty(item => item.PushedAt, (DateTime?)null), cancellationToken);
}
