using HillyStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HillyStore.Infrastructure.Persistence.Configurations;

public class SheinOrderConfiguration : IEntityTypeConfiguration<SheinOrder>
{
    public void Configure(EntityTypeBuilder<SheinOrder> builder)
    {
        builder.ToTable("shein_orders");

        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).HasColumnName("id");
        builder.Property(o => o.SaleItemId).HasColumnName("sale_item_id");
        // Token: no se compra un encargo que se está anulando
        builder.Property(o => o.Status).HasColumnName("status").HasMaxLength(20).HasConversion<string>().IsConcurrencyToken();
        builder.Property(o => o.Link).HasColumnName("link").HasMaxLength(1000);
        builder.Property(o => o.PurchaseId).HasColumnName("purchase_id");
        builder.Property(o => o.TrackingNumber).HasColumnName("tracking_number").HasMaxLength(60);
        builder.Property(o => o.PurchasedOn).HasColumnName("purchased_on");
        builder.Property(o => o.PurchasedQuantity).HasColumnName("purchased_quantity");
        builder.Property(o => o.RefundedQuantity).HasColumnName("refunded_quantity");
        builder.Property(o => o.ExpectedOn).HasColumnName("expected_on");
        builder.Property(o => o.ArrivedOn).HasColumnName("arrived_on");
        builder.Property(o => o.DeliveredOn).HasColumnName("delivered_on");

        builder.HasOne(o => o.SaleItem)
            .WithOne(i => i.SheinOrder)
            .HasForeignKey<SheinOrder>(o => o.SaleItemId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(o => o.Purchase)
            .WithMany(p => p.Orders)
            .HasForeignKey(o => o.PurchaseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(o => o.Status);
        builder.HasIndex(o => o.PurchasedOn);
    }
}

public class SheinPurchaseConfiguration : IEntityTypeConfiguration<SheinPurchase>
{
    public void Configure(EntityTypeBuilder<SheinPurchase> builder)
    {
        builder.ToTable("shein_purchases");

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasColumnName("id");
        builder.Property(p => p.SupplierOrderNumber).HasColumnName("supplier_order_number").HasMaxLength(60);
        builder.Property(p => p.PurchasedOn).HasColumnName("purchased_on");
        builder.Property(p => p.ExtraCost).HasColumnName("extra_cost").HasColumnType("decimal(10,2)");
    }
}
