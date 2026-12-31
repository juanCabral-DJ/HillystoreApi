using HillyStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HillyStore.Infrastructure.Persistence.Configurations;

public class StoreSettingsConfiguration : IEntityTypeConfiguration<StoreSettings>
{
    public void Configure(EntityTypeBuilder<StoreSettings> builder)
    {
        builder.ToTable("store_settings");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).HasColumnName("id");

        builder.Property(s => s.WhatsAppNumber)
            .HasColumnName("whatsapp_number")
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(s => s.Address)
            .HasColumnName("address")
            .HasMaxLength(250)
            .IsRequired();

        builder.Property(s => s.OpensAt)
            .HasColumnName("opens_at")
            .HasMaxLength(10)
            .IsRequired();

        builder.Property(s => s.ClosesAt)
            .HasColumnName("closes_at")
            .HasMaxLength(10)
            .IsRequired();

        builder.Property(s => s.InstagramUrl)
            .HasColumnName("instagram_url")
            .HasMaxLength(300)
            .IsRequired();

        builder.Property(s => s.FacebookUrl)
            .HasColumnName("facebook_url")
            .HasMaxLength(300);

        builder.Property(s => s.TikTokUrl)
            .HasColumnName("tiktok_url")
            .HasMaxLength(300);

        builder.Property(s => s.DepositPercentage)
            .HasColumnName("deposit_percentage")
            .IsRequired();

        builder.Property(s => s.SheinMinDays)
            .HasColumnName("shein_min_days")
            .IsRequired();

        builder.Property(s => s.SheinMaxDays)
            .HasColumnName("shein_max_days")
            .IsRequired();

        // Desactivada hasta que la tienda defina sus reglas en el panel
        builder.Property(s => s.LoyaltyEnabled)
            .HasColumnName("loyalty_enabled");

        builder.Property(s => s.LoyaltyStampsRequired)
            .HasColumnName("loyalty_stamps_required")
            .HasDefaultValue(10);

        builder.Property(s => s.LoyaltyMinPurchase)
            .HasColumnName("loyalty_min_purchase")
            .HasColumnType("decimal(10,2)");

        builder.Property(s => s.LoyaltyRewardPercentage)
            .HasColumnName("loyalty_reward_percentage")
            .HasDefaultValue(20);
    }
}
