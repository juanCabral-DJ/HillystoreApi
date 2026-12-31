using HillyStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HillyStore.Infrastructure.Persistence.Configurations;

public class SalePaymentConfiguration : IEntityTypeConfiguration<SalePayment>
{
    public void Configure(EntityTypeBuilder<SalePayment> builder)
    {
        builder.ToTable("sale_payments");

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasColumnName("id");
        builder.Property(p => p.SaleId).HasColumnName("sale_id");
        builder.Property(p => p.RequestId).HasColumnName("request_id");
        builder.Property(p => p.Amount).HasColumnName("amount").HasColumnType("decimal(12,2)");
        builder.Property(p => p.Method).HasColumnName("method").HasMaxLength(20).HasConversion<string>();
        builder.Property(p => p.PaidAt).HasColumnName("paid_at");
        builder.Property(p => p.CreatedAt).HasColumnName("created_at");
        builder.Property(p => p.VoidedAt).HasColumnName("voided_at");
        builder.Property(p => p.VoidReason).HasColumnName("void_reason").HasMaxLength(250);

        builder.HasOne(p => p.Sale)
            .WithMany(s => s.Payments)
            .HasForeignKey(p => p.SaleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(p => p.RequestId).IsUnique();
        builder.HasIndex(p => p.PaidAt);
    }
}
