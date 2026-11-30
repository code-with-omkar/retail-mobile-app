using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Api.Security;

namespace QuickCommerce.Api.Controllers;

[ApiController]
[Route("api/orders")]
[Authorize(Policy = SecurityPolicies.Orders)]
public sealed class OrdersController(
    IOrderService orderService,
    ICustomerOrderService customerOrderService,
    ICurrentUserContextResolver currentUserContextResolver,
    IAuthorizationScopeService scopeService,
    ICommerceStore data,
    Microsoft.AspNetCore.Authorization.IAuthorizationService? authorization = null) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Orders(CancellationToken cancellationToken)
    {
        var context = await currentUserContextResolver.ResolveAsync(cancellationToken);
        if (context?.Role == QuickCommerce.Domain.Role.Customer)
        {
            var customerOrders = await customerOrderService.GetHistoryAsync(cancellationToken);
            return customerOrders is null ? Forbid() : Ok(new { success = true, data = customerOrders });
        }

        var scope = await scopeService.ResolveAsync(cancellationToken);
        if (scope is null)
        {
            return Forbid();
        }

        var orders = await data.GetScopedOrderSummariesAsync(scope.OrganizationId, await OperatingStoresAsync(scope, cancellationToken), scope.IsApplicationAdmin, cancellationToken);
        return Ok(new { success = true, data = orders });
    }

    /// <summary>The portal's order list, a page at a time, with the stores the caller may filter by. Not for customers.</summary>
    [HttpGet("paged")]
    public async Task<IActionResult> Paged([FromQuery] string? search, [FromQuery] QuickCommerce.Domain.OrderStatus[]? status, [FromQuery] Guid[]? storeId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var context = await currentUserContextResolver.ResolveAsync(cancellationToken);
        var scope = context?.Role == QuickCommerce.Domain.Role.Customer ? null : await scopeService.ResolveAsync(cancellationToken);
        if (scope is null)
        {
            return Forbid();
        }

        var stores = await OperatingStoresAsync(scope, cancellationToken);
        var query = new AdminOrderQuery(search, status, storeId, page, pageSize).Clamped();
        var (items, total) = await data.GetScopedOrderPageAsync(scope.OrganizationId, stores, scope.IsApplicationAdmin, query, cancellationToken);
        var counts = await data.GetScopedOrderCountsAsync(scope.OrganizationId, stores, scope.IsApplicationAdmin, query, cancellationToken);
        var choices = (await data.GetScopedStoresAsync(scope.OrganizationId, stores, scope.IsApplicationAdmin, cancellationToken))
            .OrderBy(store => store.Name).Select(store => new AdminOrderStore(store.Id, store.Name, counts.ByStore.GetValueOrDefault(store.Id))).ToArray();
        // So the portal shows action buttons only to those who may use them. Another organization is only ever looked at.
        var canOperate = scope.ActingFromOrganizationId is null && authorization is not null && (await authorization.AuthorizeAsync(User, QuickCommerce.Api.Security.SecurityPolicies.StoreOrderOperations)).Succeeded;
        return Ok(new { success = true, data = new AdminOrderPage(items, total, query.Page, query.PageSize, choices, counts.ByStatus.ToDictionary(item => (int)item.Key, item => item.Value), canOperate) });
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateOrderRequest request, CancellationToken cancellationToken)
    {
        var result = await orderService.CreateOrderAsync(request, cancellationToken);
        return result.Status switch
        {
            CreateOrderStatus.Created => Created($"/api/orders/{result.Order!.Id}", new { success = true, data = result.Order }),
            CreateOrderStatus.InvalidRequest => BadRequest(Failure(result.Message!)),
            CreateOrderStatus.NoServiceableStore => Conflict(Failure(result.Message!)),
            CreateOrderStatus.InventoryConflict => Conflict(Failure(result.Message!)),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var context = await currentUserContextResolver.ResolveAsync(cancellationToken);
        var order = context?.Role == QuickCommerce.Domain.Role.Customer
            ? await customerOrderService.GetDetailsAsync(id, cancellationToken)
            : await GetScopedOrderAsync(id, cancellationToken);
        return order is { }
            ? Ok(new { success = true, data = order })
            : NotFound(new { success = false, message = "Order not found", errors = Array.Empty<string>() });
    }

    /// <summary>
    /// The stores whose orders staff see, which are the ones they can change statuses in: a store manager's assigned stores, otherwise the primary store.
    /// Application admins are not limited by store. A user with no operating store sees none.
    /// </summary>
    private async Task<IReadOnlySet<Guid>> OperatingStoresAsync(QuickCommerce.Application.DTOs.AuthorizationScope scope, CancellationToken cancellationToken)
    {
        if (scope.IsApplicationAdmin)
        {
            return scope.StoreIds;
        }

        var context = await currentUserContextResolver.ResolveAsync(cancellationToken);
        return context?.OrderStoreIds ?? new HashSet<Guid>();
    }

    private static object Failure(string message) => new { success = false, message, errors = Array.Empty<string>() };

    private async Task<OrderResponse?> GetScopedOrderAsync(Guid id, CancellationToken cancellationToken)
    {
        var scope = await scopeService.ResolveAsync(cancellationToken);
        if (scope is null) return null;
        var orders = await data.GetScopedOrdersAsync(scope.OrganizationId, await OperatingStoresAsync(scope, cancellationToken), scope.IsApplicationAdmin, cancellationToken);
        return orders.FirstOrDefault(order => order.Id == id) is { } order ? Map(order) : null;
    }

    private static OrderResponse Map(QuickCommerce.Domain.Order order) => new(
        order.Id,
        order.OrderNumber,
        order.UserId,
        order.StoreId,
        order.TotalAmount,
        order.Status,
        order.DeliveryAddress,
        order.Latitude,
        order.Longitude,
        order.CreatedAt,
        order.Items.Select(item => new OrderItemResponse(item.ProductId, item.ProductNameSnapshot, item.UnitPrice, item.Quantity, item.TotalPrice, item.VariantId, item.VariantLabelSnapshot)).ToArray(),
        order.StatusHistory.Select(history => new OrderStatusHistoryResponse(history.Status, history.ChangedAt)).ToArray(),
        order.SubtotalAmount,
        order.DeliveryFee,
        order.HandlingFee,
        order.PaymentMethod,
        order.ReceiverName,
        order.ReceiverPhone,
        EstimatedDeliveryMinutes: order.EstimatedDeliveryMinutes,
        PaymentStatus: order.PaymentStatus,
        PaymentExpiresAt: order.PaymentExpiresAt,
        Note: order.OrderNote,
        OutOfStockChoice: order.OutOfStockChoice);
}
