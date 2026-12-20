using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Application.Services;
using QuickCommerce.Application.Validators;

namespace QuickCommerce.Application.DependencyInjection;

public static class ApplicationServiceRegistration
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<CreateOrderRequestValidator>();
        // The API registers validated settings from configuration first; these are the fallback defaults.
        services.TryAddSingleton(new DeliverySettings());
        services.TryAddSingleton<IDeliveryEstimator, DeliveryEstimator>();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(new AddressSettings());
        services.TryAddSingleton(new PricingSettings());
        services.TryAddSingleton(new PaymentSettings());
        services.AddScoped<ICustomerPaymentService, PaymentService>();
        services.AddScoped<IPaymentWebhookService, PaymentWebhookService>();
        services.AddScoped<IPaymentMaintenance, PaymentMaintenance>();
        services.AddScoped<ICampaignAdminService, CampaignAdminService>();
        services.AddScoped<IOfferFeeService, OfferFeeService>();
        services.AddScoped<ICampaignPaymentService, CampaignPaymentService>();
        services.AddScoped<ICampaignPaymentMaintenance, CampaignPaymentMaintenance>();
        services.AddScoped<IPlacementService, PlacementService>();
        services.AddScoped<IDeliveryService, DeliveryService>();
        services.AddScoped<IDispatchService, DispatchService>();
        services.AddScoped<IDeviceService, DeviceService>();
        services.AddScoped<PushDispatcher>();
        services.AddScoped<ISignInService, SignInService>();
        services.AddScoped<IAccountDeletionService, AccountDeletionService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IFavouriteService, FavouriteService>();
        services.AddScoped<IPurchaseHistoryService, PurchaseHistoryService>();
        services.AddScoped<ICommissionService, CommissionService>();
        services.AddScoped<ICouponService, CouponService>();
        services.AddScoped<IReferralService, ReferralService>();
        services.AddScoped<ISuggestionService, SuggestionService>();
        services.AddScoped<IHomeSectionService, HomeSectionService>();
        services.AddScoped<IReferralRewards>(provider => provider.GetRequiredService<IReferralService>());
        services.AddScoped<IFestivalService, FestivalService>();
        services.AddScoped<IAdService, AdService>();
        services.AddScoped<IPortalAlertService, PortalAlertService>();
        services.AddScoped<IOrderIssueService, OrderIssueService>();
        services.AddScoped<ISlotService, SlotService>();
        services.AddScoped<ITodayService, TodayService>();
        services.AddScoped<IAnalyticsService, AnalyticsService>();
        services.AddScoped<ITrackingService, TrackingService>();
        services.AddScoped<IOrderChangeService, OrderChangeService>();
        services.AddScoped<IReplacementService, ReplacementService>();
        services.AddScoped<IRatingService, RatingService>();
        services.AddScoped<ICatalogAdminService, CatalogAdminService>();
        services.AddScoped<ICategoryAdminService, CategoryAdminService>();
        services.AddScoped<IStockService, StockService>();
        services.AddScoped<IPlacementMaintenance, PlacementMaintenance>();
        services.AddScoped<IServiceabilityService, ServiceabilityService>();
        services.AddScoped<IAddressService, AddressService>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<ICatalogService, CatalogService>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<ICartService, CartService>();
        services.AddScoped<ICheckoutService, CheckoutService>();
        services.AddScoped<IOrderOperationsService, OrderOperationsService>();
        services.AddScoped<ICustomerOrderService, CustomerOrderService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IStoreSelectionService, StoreSelectionService>();
        return services;
    }
}
