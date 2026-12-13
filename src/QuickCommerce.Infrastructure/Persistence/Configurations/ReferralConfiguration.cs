using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuickCommerce.Domain;

namespace QuickCommerce.Infrastructure.Persistence.Configurations;

public sealed class ReferralSettingsConfiguration : IEntityTypeConfiguration<ReferralSettings>
{
    public void Configure(EntityTypeBuilder<ReferralSettings> builder)
    {
        builder.HasKey(item => item.OrganizationId);
        builder.Property(item => item.FriendAmount).HasPrecision(18, 2);
        builder.Property(item => item.ReferrerAmount).HasPrecision(18, 2);
        builder.Property(item => item.MinOrder).HasPrecision(18, 2);
        builder.Property(item => item.UpdatedAt).HasColumnType("datetime2");
        builder.HasOne<Organization>().WithMany().HasForeignKey(item => item.OrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ReferralConfiguration : IEntityTypeConfiguration<Referral>
{
    public void Configure(EntityTypeBuilder<Referral> builder)
    {
        builder.HasKey(item => item.Id);
        builder.Property(item => item.CreatedAt).HasColumnType("datetime2");
        builder.Property(item => item.RewardedAt).HasColumnType("datetime2");
        // A customer is brought in once, and nobody brings in themselves.
        builder.HasIndex(item => item.ReferredUserId).IsUnique();
        builder.HasIndex(item => item.ReferrerUserId);
        builder.HasOne<Organization>().WithMany().HasForeignKey(item => item.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(item => item.ReferrerUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(item => item.ReferredUserId).OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(table => table.HasCheckConstraint("CK_Referrals_NotSelf", "[ReferrerUserId] <> [ReferredUserId]"));
    }
}
