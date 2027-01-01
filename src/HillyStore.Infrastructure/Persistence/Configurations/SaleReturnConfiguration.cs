using HillyStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HillyStore.Infrastructure.Persistence.Configurations;

public class SaleReturnConfiguration : IEntityTypeConfiguration<SaleReturn>
{
    public void Configure(EntityTypeBuilder<SaleReturn> builder)
    {
        builder.ToTable("sale_returns");

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).HasColumnName("id");
        builder.Property(r => r.SaleId).HasColumnName("sale_id");
        builder.Property(r => r.RequestId).HasColumnName("request_id");
        builder.Property(r => r.Amount).HasColumnName("amount").HasColumnType("decimal(12,2)");
        builder.Property(r => r.Reason).HasColumnName("reason").HasMaxLength(250).IsRequired();
        builder.Property(r => r.CreatedAt).HasColumnName("created_at");

        builder.HasOne(r => r.Sale)
            .WithMany(s => s.Returns)
            .HasForeignKey(r => r.SaleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(r => r.RequestId).IsUnique();
    }
}

public class SaleReturnItemConfiguration : IEntityTypeConfiguration<SaleReturnItem>
{
    public void Configure(EntityTypeBuilder<SaleReturnItem> builder)
    {
        builder.ToTable("sale_return_items");

        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).HasColumnName("id");
        builder.Property(i => i.SaleReturnId).HasColumnName("sale_return_id");
        builder.Property(i => i.SaleItemId).HasColumnName("sale_item_id");
        builder.Property(i => i.Quantity).HasColumnName("quantity");
        builder.Property(i => i.Amount).HasColumnName("amount").HasColumnType("decimal(12,2)");
        builder.Property(i => i.IsDamaged).HasColumnName("is_damaged");

        builder.HasOne(i => i.SaleReturn)
            .WithMany(r => r.Items)
            .HasForeignKey(i => i.SaleReturnId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(i => i.SaleItem)
            .WithMany()
            .HasForeignKey(i => i.SaleItemId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class SaleRefundConfiguration : IEntityTypeConfiguration<SaleRefund>
{
    public void Configure(EntityTypeBuilder<SaleRefund> builder)
    {
        builder.ToTable("sale_refunds");

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).HasColumnName("id");
        builder.Property(r => r.SaleId).HasColumnName("sale_id");
        builder.Property(r => r.Amount).HasColumnName("amount").HasColumnType("decimal(12,2)");
        builder.Property(r => r.Method).HasColumnName("method").HasMaxLength(20).HasConversion<string>();
        builder.Property(r => r.RefundedAt).HasColumnName("refunded_at");

        builder.HasOne(r => r.Sale)
            .WithMany(s => s.Refunds)
            .HasForeignKey(r => r.SaleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(r => r.RefundedAt);
    }
}
