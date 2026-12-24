using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Domain;

namespace QuickCommerce.Infrastructure.Persistence;

public sealed class EfStoreRegistrationStore(QuickCommerceDbContext db) : IStoreRegistrationStore
{
    public async Task<Guid?> ResolveOrganizationAsync(Guid? configuredOrganizationId, CancellationToken cancellationToken = default)
    {
        if (configuredOrganizationId is { } configured)
        {
            return await db.Organizations.AnyAsync(organization => organization.Id == configured && organization.IsActive, cancellationToken) ? configured : null;
        }

        var active = await db.Organizations.Where(organization => organization.IsActive).Select(organization => organization.Id).Take(2).ToListAsync(cancellationToken);
        return active.Count == 1 ? active[0] : null;
    }

    public Task<bool> ReferenceExistsAsync(string referenceCode, CancellationToken cancellationToken = default) =>
        db.StoreRegistrations.AnyAsync(registration => registration.ReferenceCode == referenceCode, cancellationToken);

    public async Task AddAsync(StoreRegistration registration, CancellationToken cancellationToken = default)
    {
        db.StoreRegistrations.Add(registration);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<StoreRegistration?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.StoreRegistrations.Include(registration => registration.Documents).SingleOrDefaultAsync(registration => registration.Id == id, cancellationToken);

    public Task<StoreRegistration?> FindLatestSelfByPhoneAsync(Guid organizationId, string ownerPhone, CancellationToken cancellationToken = default) =>
        db.StoreRegistrations.Include(registration => registration.Documents)
            .Where(registration => registration.OrganizationId == organizationId && registration.Source == StoreRegistrationSource.Self && registration.OwnerPhone == ownerPhone)
            .OrderByDescending(registration => registration.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<StoreRegistration?> FindByReferenceAsync(string referenceCode, CancellationToken cancellationToken = default) =>
        db.StoreRegistrations.AsNoTracking().SingleOrDefaultAsync(registration => registration.ReferenceCode == referenceCode, cancellationToken);

    public async Task<IReadOnlyList<StoreRegistration>> ListAsync(Guid organizationId, StoreRegistrationStatus? status, CancellationToken cancellationToken = default)
    {
        var query = db.StoreRegistrations.AsNoTracking().Include(registration => registration.Documents).Where(registration => registration.OrganizationId == organizationId);
        if (status is { } wanted) query = query.Where(registration => registration.Status == wanted);
        return await query.OrderByDescending(registration => registration.CreatedAt).Take(500).ToListAsync(cancellationToken);
    }

    public Task<bool> StoreNameExistsAsync(Guid organizationId, string name, CancellationToken cancellationToken = default) =>
        db.Stores.AnyAsync(store => store.OrganizationId == organizationId && store.Name == name, cancellationToken);

    public void AddDocument(StoreRegistration registration, StoreRegistrationDocument document)
    {
        document.RegistrationId = registration.Id;
        db.StoreRegistrationDocuments.Add(document); // explicit Added state (the Guid key is set in code); EF also links it into registration.Documents
    }

    public void RemoveDocument(StoreRegistration registration, StoreRegistrationDocument document)
    {
        registration.Documents.Remove(document);
        db.StoreRegistrationDocuments.Remove(document);
    }

    public Task SaveAsync(CancellationToken cancellationToken = default) => db.SaveChangesAsync(cancellationToken);

    public async Task<bool> TryApproveAsync(StoreRegistration registration, Store store, CancellationToken cancellationToken = default)
    {
        db.Stores.Add(store);
        try
        {
            await db.SaveChangesAsync(cancellationToken); // store and registration change together
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            db.Entry(store).State = EntityState.Detached;
            return false;
        }
    }
}
