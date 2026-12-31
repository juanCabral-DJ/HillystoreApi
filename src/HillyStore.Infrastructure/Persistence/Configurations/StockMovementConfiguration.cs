using HillyStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HillyStore.Infrastructure.Persistence.Configurations;

public class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.ToTable("stock_movements");

        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).HasColumnName("id");
        builder.Property(m => m.ProductId).HasColumnName("product_id");
        builder.Property(m => m.SizeLabel).HasColumnName("size_label").HasMaxLength(30);
        builder.Property(m => m.Type).HasColumnName("type").HasMaxLength(20).HasConversion<string>();
        builder.Property(m => m.Reason).HasColumnName("reason").HasMaxLength(30).HasConversion<string>();
        builder.Property(m => m.Change).HasColumnName("change");
        builder.Property(m => m.QuantityAfter).HasColumnName("quantity_after");
        builder.Property(m => m.UnitCost).HasColumnName("unit_cost").HasColumnType("decimal(10,2)");
        builder.Property(m => m.SaleId).HasColumnName("sale_id");
        builder.Property(m => m.Note).HasColumnName("note").HasMaxLength(250);
        builder.Property(m => m.CreatedAt).HasColumnName("created_at");

        builder.HasOne(m => m.Product)
            .WithMany()
            .HasForeignKey(m => m.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(m => m.Sale)
            .WithMany()
            .HasForeignKey(m => m.SaleId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
