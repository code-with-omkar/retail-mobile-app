using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuickCommerce.Domain;

namespace QuickCommerce.Infrastructure.Persistence.Configurations;

public sealed class StoreRegistrationConfiguration : IEntityTypeConfiguration<StoreRegistration>
{
    public void Configure(EntityTypeBuilder<StoreRegistration> builder)
    {
        builder.HasKey(registration => registration.Id);
        builder.HasOne(registration => registration.Organization).WithMany().HasForeignKey(registration => registration.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(registration => registration.Store).WithMany().HasForeignKey(registration => registration.StoreId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(registration => registration.ReferenceCode).HasMaxLength(20).IsRequired();
        builder.Property(registration => registration.Source).HasConversion<string>().HasMaxLength(20);
        builder.Property(registration => registration.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(registration => registration.StoreName).HasMaxLength(160);
        builder.Property(registration => registration.Address).HasMaxLength(500);
        builder.Property(registration => registration.Latitude).HasPrecision(9, 6);
        builder.Property(registration => registration.Longitude).HasPrecision(9, 6);
        builder.Property(registration => registration.ServiceRadiusKm).HasPrecision(9, 2);
        builder.Property(registration => registration.StorePhone).HasMaxLength(20);
        builder.Property(registration => registration.OwnerName).HasMaxLength(160);
        builder.Property(registration => registration.OwnerPhone).HasMaxLength(20);
        builder.Property(registration => registration.OwnerEmail).HasMaxLength(254);
        builder.Property(registration => registration.Pan).HasMaxLength(10);
        builder.Property(registration => registration.GstNumber).HasMaxLength(15);
        builder.Property(registration => registration.LicenseNumber).HasMaxLength(50);
        builder.Property(registration => registration.BankAccountHolder).HasMaxLength(160);
        builder.Property(registration => registration.BankIfsc).HasMaxLength(11);
        builder.Property(registration => registration.BankAccountLast4).HasMaxLength(4);
        builder.Property(registration => registration.BankAccountProtected).HasMaxLength(1000);
        builder.Property(registration => registration.ReviewNote).HasMaxLength(1000);
        builder.HasIndex(registration => registration.OwnerPhone);
        builder.HasIndex(registration => registration.ReferenceCode).IsUnique();
        builder.HasIndex(registration => new { registration.OrganizationId, registration.Status, registration.CreatedAt });
    }
}
