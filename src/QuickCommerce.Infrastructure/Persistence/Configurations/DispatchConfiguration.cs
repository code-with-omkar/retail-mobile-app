using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuickCommerce.Domain;

namespace QuickCommerce.Infrastructure.Persistence.Configurations;

public sealed class DispatchSettingsConfiguration : IEntityTypeConfiguration<DispatchSettings>
{
    public void Configure(EntityTypeBuilder<DispatchSettings> builder)
    {
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).ValueGeneratedNever();
    }
}

public sealed class PartnerDutyConfiguration : IEntityTypeConfiguration<PartnerDuty>
{
    public void Configure(EntityTypeBuilder<PartnerDuty> builder)
    {
        builder.HasKey(item => item.PartnerId);
        builder.Property(item => item.PartnerId).ValueGeneratedNever();
        builder.HasOne<User>().WithMany().HasForeignKey(item => item.PartnerId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class DeliveryOfferConfiguration : IEntityTypeConfiguration<DeliveryOffer>
{
    public void Configure(EntityTypeBuilder<DeliveryOffer> builder)
    {
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Outcome).HasMaxLength(12).IsRequired();
        builder.HasIndex(item => new { item.PartnerId, item.Outcome });
        builder.HasIndex(item => item.OrderId);
        builder.HasOne<Order>().WithMany().HasForeignKey(item => item.OrderId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(item => item.PartnerId).OnDelete(DeleteBehavior.NoAction);
    }
}
