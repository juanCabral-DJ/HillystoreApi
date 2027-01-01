using HillyStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HillyStore.Infrastructure.Persistence.Configurations;

public class SaleItemConfiguration : IEntityTypeConfiguration<SaleItem>
{
    public void Configure(EntityTypeBuilder<SaleItem> builder)
    {
        builder.ToTable("sale_items");

        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).HasColumnName("id");
        builder.Property(i => i.SaleId).HasColumnName("sale_id");
        builder.Property(i => i.Kind).HasColumnName("kind").HasMaxLength(20).HasConversion<string>();
        builder.Property(i => i.ProductId).HasColumnName("product_id");
        builder.Property(i => i.Description).HasColumnName("description").HasMaxLength(250).IsRequired();
        builder.Property(i => i.SizeLabel).HasColumnName("size_label").HasMaxLength(30);
        builder.Property(i => i.Quantity).HasColumnName("quantity");
        builder.Property(i => i.RegularPrice).HasColumnName("regular_price").HasColumnType("decimal(10,2)");
        builder.Property(i => i.UnitPrice).HasColumnName("unit_price").HasColumnType("decimal(10,2)");
        builder.Property(i => i.UnitCost).HasColumnName("unit_cost").HasColumnType("decimal(10,2)");
        builder.Property(i => i.DiscountAmount).HasColumnName("discount_amount").HasColumnType("decimal(12,2)");
        builder.Property(i => i.Total).HasColumnName("total").HasColumnType("decimal(12,2)");
        builder.Property(i => i.StockDeducted).HasColumnName("stock_deducted");
        builder.Property(i => i.ReturnedQuantity).HasColumnName("returned_quantity").IsConcurrencyToken();
        builder.Property(i => i.RecoveredQuantity).HasColumnName("recovered_quantity");

        builder.HasOne(i => i.Sale)
            .WithMany(s => s.Items)
            .HasForeignKey(i => i.SaleId)
            .OnDelete(DeleteBehavior.Cascade);

        // Borrar una prenda no borra su historial de ventas
        builder.HasOne(i => i.Product)
            .WithMany()
            .HasForeignKey(i => i.ProductId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
