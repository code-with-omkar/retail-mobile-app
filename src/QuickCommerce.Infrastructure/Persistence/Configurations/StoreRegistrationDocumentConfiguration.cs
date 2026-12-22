using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuickCommerce.Domain;

namespace QuickCommerce.Infrastructure.Persistence.Configurations;

public sealed class StoreRegistrationDocumentConfiguration : IEntityTypeConfiguration<StoreRegistrationDocument>
{
    public void Configure(EntityTypeBuilder<StoreRegistrationDocument> builder)
    {
        builder.HasKey(document => document.Id);
        builder.HasOne(document => document.Registration).WithMany(registration => registration.Documents).HasForeignKey(document => document.RegistrationId).OnDelete(DeleteBehavior.Cascade);
        builder.Property(document => document.Type).HasConversion<string>().HasMaxLength(30);
        builder.Property(document => document.FileName).HasMaxLength(200).IsRequired();
        builder.Property(document => document.ContentType).HasMaxLength(100).IsRequired();
        builder.Property(document => document.StorageKey).HasMaxLength(64).IsRequired();
        builder.Property(document => document.Sha256).HasMaxLength(64).IsRequired();
        builder.HasIndex(document => new { document.RegistrationId, document.Type }).IsUnique();
    }
}

public sealed class PhoneVerificationConfiguration : IEntityTypeConfiguration<PhoneVerification>
{
    public void Configure(EntityTypeBuilder<PhoneVerification> builder)
    {
        builder.HasKey(verification => verification.Id);
        builder.Property(verification => verification.PhoneNumber).HasMaxLength(20).IsRequired();
        builder.Property(verification => verification.CodeHash).HasMaxLength(64).IsRequired();
        builder.Property(verification => verification.TokenHash).HasMaxLength(64);
        builder.Property(verification => verification.RequestedFromIp).HasMaxLength(64);
        builder.HasIndex(verification => new { verification.PhoneNumber, verification.CreatedAt });
        builder.HasIndex(verification => verification.TokenHash).HasFilter("[TokenHash] IS NOT NULL");
    }
}
