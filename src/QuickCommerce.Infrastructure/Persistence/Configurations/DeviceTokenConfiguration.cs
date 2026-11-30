using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuickCommerce.Domain;

namespace QuickCommerce.Infrastructure.Persistence.Configurations;

public sealed class DeviceTokenConfiguration : IEntityTypeConfiguration<DeviceToken>
{
    public void Configure(EntityTypeBuilder<DeviceToken> builder)
    {
        builder.HasKey(device => device.Id);
        builder.Property(device => device.Token).HasMaxLength(500).IsRequired();
        builder.Property(device => device.App).HasMaxLength(20).IsRequired();
        builder.Property(device => device.Language).HasMaxLength(2).IsRequired();
        builder.Property(device => device.CreatedAt).HasColumnType("datetime2");
        builder.Property(device => device.UpdatedAt).HasColumnType("datetime2");
        // One phone, one owner.
        builder.HasIndex(device => device.Token).IsUnique();
        builder.HasIndex(device => new { device.UserId, device.App });
        builder.HasOne(device => device.User).WithMany().HasForeignKey(device => device.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
