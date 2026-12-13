using QuickCommerce.Application.DTOs;
using QuickCommerce.Domain;

namespace QuickCommerce.Application.Interfaces;

public interface ICommerceStore
{
    Task<AdminDashboardSnapshot> GetAdminDashboardAsync(Guid organizationId, IReadOnlySet<Guid> storeIds, bool isApplicationAdmin, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Category>> GetCategoriesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Product>> GetProductsAsync(string? search, Guid? categoryId, CancellationToken cancellationToken = default);
    Task<Product?> GetProductAsync(Guid id, CancellationToken cancellationToken = default);
    /// <summary>Translations for the given products in a single query.</summary>
    /// <summary>Stock rows of one store for the given variants, in a single query.</summary>
    Task<IReadOnlyList<StoreVariantInventory>> GetStoreVariantInventoryAsync(Guid storeId, IReadOnlyCollection<Guid> variantIds, CancellationToken cancellationToken = default);
    /// <summary>Every variant (active or not) of the given products, in a single query, ordered by sort order.</summary>
    /// <summary>The pictures that can stand in for these products' missing ones (see ProductImages).</summary>
    Task<QuickCommerce.Application.Services.ImageLibrary> GetImageLibraryAsync(IReadOnlyCollection<Product> products, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductVariant>> GetVariantsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default);
    Task<ProductVariant?> GetVariantAsync(Guid variantId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProductTranslation>> GetProductTranslationsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CategoryTranslation>> GetCategoryTranslationsAsync(CancellationToken cancellationToken = default);
    /// <summary>Active products only, filtered and paged in the data store, ordered by name then id so pages are stable.</summary>
    Task<(IReadOnlyList<Product> Items, int TotalCount)> GetActiveProductPageAsync(string? search, Guid? categoryId, int skip, int take, CancellationToken cancellationToken = default);
    /// <summary>Like <see cref="GetActiveProductPageAsync"/> but only products the store carries (has a stock row for any variant of), whatever the quantity.</summary>
    Task<(IReadOnlyList<Product> Items, int TotalCount)> GetStoreProductPageAsync(Guid storeId, string? search, Guid? categoryId, int skip, int take, CancellationToken cancellationToken = default);
    /// <summary>Category ids of the active products a store carries.</summary>
    Task<IReadOnlyList<Guid>> GetCarriedCategoryIdsAsync(Guid storeId, CancellationToken cancellationToken = default);
    /// <summary>Ids of the stores that carry at least one active product.</summary>
    Task<IReadOnlyList<Guid>> GetStoreIdsCarryingProductsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Store>> GetStoresAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Store>> GetScopedStoresAsync(Guid organizationId, IReadOnlySet<Guid> storeIds, bool isApplicationAdmin, CancellationToken cancellationToken = default);
    /// <summary>All variant stock rows. Used where a store must be chosen for a whole order.</summary>
    Task<IReadOnlyList<StoreVariantInventory>> GetVariantInventoryAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Order>> GetOrdersAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Order>> GetScopedOrdersAsync(Guid organizationId, IReadOnlySet<Guid> storeIds, bool isApplicationAdmin, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AdminOrderResponse>> GetScopedOrderSummariesAsync(Guid organizationId, IReadOnlySet<Guid> storeIds, bool isApplicationAdmin, CancellationToken cancellationToken = default);
    Task<Order?> GetOrderAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Order>> GetCustomerOrdersAsync(Guid userId, Guid organizationId, CancellationToken cancellationToken = default);
    Task<Order?> GetCustomerOrderAsync(Guid orderId, Guid userId, Guid organizationId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Cancels the customer's own order while the shop has not accepted it (status Pending): the stock of every line goes back and a notification is written,
    /// in one transaction. Cancelling again returns the same order. Another customer's order is not found.
    /// </summary>
    Task<CancelCommitResult> TryCancelCustomerOrderAsync(Guid orderId, Guid userId, Guid organizationId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Notification>> GetNotificationsAsync(Guid customerId, bool unreadOnly, CancellationToken cancellationToken = default);
    Task<bool> SetNotificationReadAsync(Guid notificationId, Guid customerId, bool isRead, CancellationToken cancellationToken = default);
    Task<int> GetUnreadNotificationCountAsync(Guid customerId, CancellationToken cancellationToken = default);
    Task SetOffersEnabledAsync(Guid customerId, bool enabled, CancellationToken cancellationToken = default);
    /// <summary>Marks every unread notification of the customer as read. Returns how many changed.</summary>
    Task<int> MarkAllNotificationsReadAsync(Guid customerId, CancellationToken cancellationToken = default);
    Task<UserContext?> GetUserContextAsync(string externalSubject, CancellationToken cancellationToken = default);
    Task<Customer?> GetCustomerByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<Store?> GetStoreAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Cart?> GetCartAsync(Guid customerId, Guid storeId, CancellationToken cancellationToken = default);
    /// <summary>The customer's most recently changed cart, in whichever store.</summary>
    Task<Cart?> GetCurrentCartAsync(Guid customerId, CancellationToken cancellationToken = default);
    /// <summary>Deletes the cart and its lines. False when there was none.</summary>
    Task<bool> DeleteCartAsync(Guid customerId, Guid storeId, CancellationToken cancellationToken = default);
    Task AddCartAsync(Cart cart, CancellationToken cancellationToken = default);
    Task SaveCartAsync(Cart cart, CancellationToken cancellationToken = default);
    /// <summary>Turns the cart into an order, taking stock, in one transaction. With an idempotency key a repeat returns the earlier order.</summary>
    Task<CheckoutCommitResult> TryCheckoutCartAsync(Guid customerId, Guid storeId, CheckoutCommit commit, CancellationToken cancellationToken = default);
    /// <summary>One page of the orders staff or an administrator may see, newest first, so a row stays put when its status changes.</summary>
    Task<(IReadOnlyList<AdminOrderResponse> Items, int TotalCount)> GetScopedOrderPageAsync(Guid organizationId, IReadOnlySet<Guid> storeIds, bool isApplicationAdmin, AdminOrderQuery query, CancellationToken cancellationToken = default);
    Task<AdminOrderCounts> GetScopedOrderCountsAsync(Guid organizationId, IReadOnlySet<Guid> storeIds, bool isApplicationAdmin, AdminOrderQuery query, CancellationToken cancellationToken = default);

    /// <summary>The store an order belongs to, or null when there is no such order.</summary>
    Task<Guid?> GetOrderStoreIdAsync(Guid orderId, CancellationToken cancellationToken = default);

    Task<OrderLifecycleResult> TryTransitionOrderAsync(Guid orderId, Guid organizationId, Guid? storeId, OrderStatus targetStatus, QuickCommerce.Application.Services.OrderRejection? rejection = null, CancellationToken cancellationToken = default);

    /// <summary>Cancels an accepted order for the store: refunds an online payment, gives back stock, coupon use and delivery window, and tells the customer.</summary>
    Task<OrderLifecycleResult> TryStaffCancelAsync(Guid orderId, Guid organizationId, Guid? storeId, QuickCommerce.Application.Services.OrderCancellation cancellation, CancellationToken cancellationToken = default);
    Task<bool> TryCreateOrderAsync(Order order, IReadOnlyCollection<InventoryAdjustment> inventoryAdjustments, CancellationToken cancellationToken = default);
}
