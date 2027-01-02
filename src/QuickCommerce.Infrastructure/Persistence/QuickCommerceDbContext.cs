using Microsoft.EntityFrameworkCore;
using QuickCommerce.Domain;

namespace QuickCommerce.Infrastructure.Persistence;

public sealed class QuickCommerceDbContext(DbContextOptions<QuickCommerceDbContext> options) : DbContext(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<OtpChallenge> OtpChallenges => Set<OtpChallenge>();
    public DbSet<FavouriteProduct> Favourites => Set<FavouriteProduct>();
    public DbSet<OrderRating> OrderRatings => Set<OrderRating>();
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<AuthorizationRole> AuthorizationRoles => Set<AuthorizationRole>();
    public DbSet<AuthorizationPermission> AuthorizationPermissions => Set<AuthorizationPermission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<UserStoreAssignment> UserStoreAssignments => Set<UserStoreAssignment>();
    public DbSet<UserCredential> UserCredentials => Set<UserCredential>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<User> Users => Set<User>();
    public DbSet<ApprovalRequest> ApprovalRequests => Set<ApprovalRequest>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<DeviceToken> DeviceTokens => Set<DeviceToken>();
    public DbSet<PasswordResetCode> PasswordResetCodes => Set<PasswordResetCode>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductTranslation> ProductTranslations => Set<ProductTranslation>();
    public DbSet<CategoryTranslation> CategoryTranslations => Set<CategoryTranslation>();
    public DbSet<Store> Stores => Set<Store>();
    public DbSet<StoreInventory> StoreInventory => Set<StoreInventory>();
    public DbSet<CustomerAddress> CustomerAddresses => Set<CustomerAddress>();
    public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();
    public DbSet<StoreVariantInventory> StoreVariantInventory => Set<StoreVariantInventory>();
    public DbSet<Cart> Carts => Set<Cart>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<CheckoutRequestRecord> CheckoutRequests => Set<CheckoutRequestRecord>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<OrderNumberCounter> OrderNumberCounters => Set<OrderNumberCounter>();
    public DbSet<Campaign> Campaigns => Set<Campaign>();
    public DbSet<CampaignStore> CampaignStores => Set<CampaignStore>();
    public DbSet<CampaignProduct> CampaignProducts => Set<CampaignProduct>();
    public DbSet<OfferFee> OfferFees => Set<OfferFee>();
    public DbSet<CommissionRate> CommissionRates => Set<CommissionRate>();
    public DbSet<AnalyticsEvent> AnalyticsEvents => Set<AnalyticsEvent>();
    public DbSet<AnalyticsDaily> AnalyticsDaily => Set<AnalyticsDaily>();
    public DbSet<DeliverySlotSetting> DeliverySlotSettings => Set<DeliverySlotSetting>();
    public DbSet<SlotBooking> SlotBookings => Set<SlotBooking>();
    public DbSet<Coupon> Coupons => Set<Coupon>();
    public DbSet<ReferralSettings> ReferralSettings => Set<ReferralSettings>();
    public DbSet<Referral> Referrals => Set<Referral>();
    public DbSet<Suggestion> Suggestions => Set<Suggestion>();
    public DbSet<HomeSection> HomeSections => Set<HomeSection>();
    public DbSet<DispatchSettings> DispatchSettings => Set<DispatchSettings>();
    public DbSet<PartnerDuty> PartnerDuties => Set<PartnerDuty>();
    public DbSet<DeliveryOffer> DeliveryOffers => Set<DeliveryOffer>();

    public DbSet<Festival> Festivals => Set<Festival>();
    public DbSet<Ad> Ads => Set<Ad>();
    public DbSet<CouponRedemption> CouponRedemptions => Set<CouponRedemption>();
    public DbSet<DeliveryLocation> DeliveryLocations => Set<DeliveryLocation>();
    public DbSet<OrderIssue> OrderIssues => Set<OrderIssue>();
    public DbSet<OrderAdjustment> OrderAdjustments => Set<OrderAdjustment>();
    public DbSet<ReplacementProposal> ReplacementProposals => Set<ReplacementProposal>();
    public DbSet<CampaignPayment> CampaignPayments => Set<CampaignPayment>();
    public DbSet<PlacementBid> PlacementBids => Set<PlacementBid>();
    public DbSet<PlacementRules> PlacementRules => Set<PlacementRules>();
    public DbSet<PaymentEvent> PaymentEvents => Set<PaymentEvent>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderStatusHistory> OrderStatusHistory => Set<OrderStatusHistory>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(QuickCommerceDbContext).Assembly);
        SeedData.Configure(modelBuilder);
    }
}
