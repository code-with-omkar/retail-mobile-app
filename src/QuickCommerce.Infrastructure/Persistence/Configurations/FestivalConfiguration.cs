using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuickCommerce.Domain;

namespace QuickCommerce.Infrastructure.Persistence.Configurations;

public sealed class FestivalConfiguration : IEntityTypeConfiguration<Festival>
{
    public void Configure(EntityTypeBuilder<Festival> builder)
    {
        builder.HasKey(festival => festival.Id);
        builder.Property(festival => festival.NameEnglish).HasMaxLength(60).IsRequired();
        builder.Property(festival => festival.NameMarathi).HasMaxLength(60).IsRequired();
        builder.Property(festival => festival.GreetingEnglish).HasMaxLength(80);
        builder.Property(festival => festival.GreetingMarathi).HasMaxLength(80);
        builder.Property(festival => festival.LineEnglish).HasMaxLength(120);
        builder.Property(festival => festival.LineMarathi).HasMaxLength(120);
        builder.Property(festival => festival.StartDate).HasColumnType("date");
        builder.Property(festival => festival.EndDate).HasColumnType("date");
        builder.Property(festival => festival.BackgroundColor).HasMaxLength(7).IsRequired();
        builder.Property(festival => festival.TextColor).HasMaxLength(7).IsRequired();
        builder.Property(festival => festival.AccentColor).HasMaxLength(7).IsRequired();
        builder.Property(festival => festival.Motif).HasMaxLength(20);
        builder.Property(festival => festival.Effect).HasMaxLength(16).IsRequired();
        builder.Property(festival => festival.ImageUrl).HasMaxLength(200);
        builder.Property(festival => festival.WelcomeAnimationUrl).HasMaxLength(300);
        builder.Property(festival => festival.WelcomeAnimationColor).HasMaxLength(7);
        builder.Property(festival => festival.HeaderAnimationUrl).HasMaxLength(300);
        builder.Property(festival => festival.HeaderAnimationColor).HasMaxLength(7);
        builder.Property(festival => festival.Status).HasMaxLength(10).IsRequired();
        builder.Property(festival => festival.CreatedAt).HasColumnType("datetime2");
        builder.Property(festival => festival.UpdatedAt).HasColumnType("datetime2");
        builder.Property(festival => festival.CreatedBy).HasMaxLength(200);
        builder.HasIndex(festival => new { festival.OrganizationId, festival.Status, festival.StartDate });
        builder.HasOne<Organization>().WithMany().HasForeignKey(festival => festival.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(table =>
        {
            table.HasCheckConstraint("CK_Festivals_Status", "[Status] IN ('Draft','Published','Off')");
            table.HasCheckConstraint("CK_Festivals_Dates", "[EndDate] >= [StartDate]");
        });
    }
}
