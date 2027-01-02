using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuickCommerce.Domain;

namespace QuickCommerce.Infrastructure.Persistence.Configurations;

public sealed class CampaignConfiguration : IEntityTypeConfiguration<Campaign>
{
    public void Configure(EntityTypeBuilder<Campaign> builder)
    {
        builder.HasKey(campaign => campaign.Id);
        builder.Property(campaign => campaign.TitleEn).HasMaxLength(160).IsRequired();
        builder.Property(campaign => campaign.BodyEn).HasMaxLength(500).IsRequired();
        builder.Property(campaign => campaign.TitleMr).HasMaxLength(160);
        builder.Property(campaign => campaign.BodyMr).HasMaxLength(500);
        builder.Property(campaign => campaign.StartsAt).HasColumnType("datetime2").IsRequired();
        builder.Property(campaign => campaign.PublishedAt).HasColumnType("datetime2");
        builder.Property(campaign => campaign.CreatedAt).HasColumnType("datetime2").IsRequired();
        builder.Property(campaign => campaign.CreatedBy).HasMaxLength(200);
        builder.Property(campaign => campaign.FeePaise).HasDefaultValue(0);
        builder.Property(campaign => campaign.PaymentStatus).HasConversion<string>().HasMaxLength(20).IsRequired().HasDefaultValue(PaymentState.NotRequired);
        builder.Property(campaign => campaign.Notify).HasDefaultValue(true);
        builder.Property(campaign => campaign.ShowOnLoad).HasDefaultValue(false);
        builder.Property(campaign => campaign.DiscountPercent).HasDefaultValue(0);
        builder.Property(campaign => campaign.EndsAt).HasColumnType("datetime2");
        builder.Property(campaign => campaign.ImageUrl).HasMaxLength(200);
        builder.Property(campaign => campaign.WelcomeAnimationUrl).HasMaxLength(300);
        builder.Property(campaign => campaign.WelcomeAnimationColor).HasMaxLength(7);
        builder.Property(campaign => campaign.CardAnimationUrl).HasMaxLength(300);
        builder.Property(campaign => campaign.CardAnimationColor).HasMaxLength(7);
        builder.Property(campaign => campaign.CardDesign).HasMaxLength(20);
        builder.Property(campaign => campaign.Ribbon).HasMaxLength(20);
        builder.Property(campaign => campaign.Animation).HasMaxLength(20);
        // A festival an offer wears cannot be removed from under it.
        builder.HasOne(campaign => campaign.Festival).WithMany().HasForeignKey(campaign => campaign.FestivalId).OnDelete(DeleteBehavior.Restrict);
        // The sender looks for campaigns that are due and not sent yet.
        builder.HasIndex(campaign => campaign.StartsAt).HasFilter("[PublishedAt] IS NULL AND [IsActive] = 1");
        builder.ToTable(table =>
        {
            table.HasCheckConstraint("CK_Campaigns_RecipientCount", "[RecipientCount] >= 0 AND [FeePaise] >= 0");
            table.HasCheckConstraint("CK_Campaigns_CardDesign", "[CardDesign] IS NULL OR [CardDesign] IN ('diwali','ganesh','navratri','holi','sankranti','padwa','eid','christmas','fresh','weekend','bigsaver','combo','freeship','newin')");
            table.HasCheckConstraint("CK_Campaigns_Discount", "[DiscountPercent] BETWEEN 0 AND 90 AND ([DiscountPercent] = 0 OR [EndsAt] IS NOT NULL)");
        });
    }
}
