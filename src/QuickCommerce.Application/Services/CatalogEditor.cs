using QuickCommerce.Application.DTOs;
using QuickCommerce.Domain;

namespace QuickCommerce.Application.Services;

/// <summary>
/// Who may change the catalogue. A category or product with no store is shared by every store and only an administrator changes it.
/// One with a store belongs to that store: its manager (and any administrator) changes it, and only that store shows and sells it.
/// </summary>
public sealed record CatalogEditor(bool IsAdmin, IReadOnlySet<Guid> Stores, Guid? PrimaryStore)
{
    public const string SharedMessage = "This is shared by all stores. Only an administrator can change it.";

    /// <summary>Null for anyone who may not edit the catalogue (store employees included).</summary>
    public static CatalogEditor? From(UserContext? context) => context switch
    {
        { Role: Role.Admin or Role.ApplicationAdmin } => new CatalogEditor(true, new HashSet<Guid>(), null),
        { Role: Role.StoreStaff, StaffCategory: Domain.StaffCategory.StoreManager, StoreId: not null } => new CatalogEditor(false, context.OrderStoreIds, context.StoreId),
        _ => null
    };

    public bool CanSee(Guid? owner) => IsAdmin || owner is null || Stores.Contains(owner.Value);

    public bool CanChange(Guid? owner) => IsAdmin || (owner is { } store && Stores.Contains(store));

    /// <summary>
    /// The store a new item belongs to. An administrator's are shared; a manager's belong to the store asked for (when it is one of theirs),
    /// else to their own. False when a manager asks for a store that is not theirs.
    /// </summary>
    public bool TryOwner(Guid? requested, out Guid? owner)
    {
        owner = IsAdmin ? null : requested ?? PrimaryStore;
        return IsAdmin || (owner is { } store && Stores.Contains(store));
    }
}
