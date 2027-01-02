using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuickCommerce.Domain;

namespace QuickCommerce.Infrastructure.Persistence.Configurations;

public sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.HasKey(category => category.Id);
        builder.Property(category => category.Name).HasMaxLength(120).IsRequired();
        // A name is used once among its siblings, within the shared categories and within each store's own. The filter is removed so that
        // "no parent" and "no store" count as values too.
        builder.HasIndex(category => new { category.StoreId, category.ParentCategoryId, category.Name }).IsUnique().HasFilter(null);
        builder.HasOne<Store>().WithMany().HasForeignKey(category => category.StoreId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Category>().WithMany().HasForeignKey(category => category.ParentCategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}
