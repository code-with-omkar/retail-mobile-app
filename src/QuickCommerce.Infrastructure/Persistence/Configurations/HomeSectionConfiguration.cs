using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuickCommerce.Domain;

namespace QuickCommerce.Infrastructure.Persistence.Configurations;

public sealed class HomeSectionConfiguration : IEntityTypeConfiguration<HomeSection>
{
    public void Configure(EntityTypeBuilder<HomeSection> builder)
    {
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Key).HasMaxLength(30).IsRequired();
        builder.Property(item => item.Background).HasMaxLength(7);
        builder.Property(item => item.BoxSize).HasMaxLength(10).IsRequired();
        builder.HasIndex(item => new { item.StoreId, item.Key }).IsUnique();
        builder.HasOne<Store>().WithMany().HasForeignKey(item => item.StoreId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Campaign>().WithMany().HasForeignKey(item => item.CampaignId).OnDelete(DeleteBehavior.SetNull);
    }
}
