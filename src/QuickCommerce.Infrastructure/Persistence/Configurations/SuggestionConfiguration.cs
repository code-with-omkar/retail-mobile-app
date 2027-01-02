using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuickCommerce.Domain;

namespace QuickCommerce.Infrastructure.Persistence.Configurations;

public sealed class SuggestionConfiguration : IEntityTypeConfiguration<Suggestion>
{
    public void Configure(EntityTypeBuilder<Suggestion> builder)
    {
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Text).HasMaxLength(1000).IsRequired();
        builder.Property(item => item.CreatedAt).HasColumnType("datetime2");
        builder.HasIndex(item => new { item.OrganizationId, item.CreatedAt });
        builder.HasIndex(item => new { item.UserId, item.CreatedAt });
        builder.HasOne<Organization>().WithMany().HasForeignKey(item => item.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(item => item.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
