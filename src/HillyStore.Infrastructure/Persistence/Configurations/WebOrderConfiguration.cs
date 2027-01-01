using HillyStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HillyStore.Infrastructure.Persistence.Configurations;

public class WebOrderConfiguration : IEntityTypeConfiguration<WebOrder>
{
    public void Configure(EntityTypeBuilder<WebOrder> builder)
    {
        builder.ToTable("web_orders");

        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).HasColumnName("id");
        builder.Property(o => o.RequestId).HasColumnName("request_id");
        builder.Property(o => o.CustomerName).HasColumnName("customer_name").HasMaxLength(120).IsRequired();
        builder.Property(o => o.CustomerPhone).HasColumnName("customer_phone").HasMaxLength(20).IsRequired();
        builder.Property(o => o.Notes).HasColumnName("notes").HasMaxLength(500);
        // Token: un pedido se convierte en venta una sola vez
        builder.Property(o => o.Status).HasColumnName("status").HasMaxLength(20).HasConversion<string>().IsConcurrencyToken();
        builder.Property(o => o.CreatedAt).HasColumnName("created_at");
        builder.Property(o => o.ResolvedAt).HasColumnName("resolved_at");
        builder.Property(o => o.RejectReason).HasColumnName("reject_reason").HasMaxLength(250);
        builder.Property(o => o.SaleId).HasColumnName("sale_id");

        builder.HasOne(o => o.Sale)
            .WithMany()
            .HasForeignKey(o => o.SaleId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(o => o.RequestId).IsUnique();
        builder.HasIndex(o => new { o.Status, o.CreatedAt });
    }
}

public class WebOrderItemConfiguration : IEntityTypeConfiguration<WebOrderItem>
{
    public void Configure(EntityTypeBuilder<WebOrderItem> builder)
    {
        builder.ToTable("web_order_items");

        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).HasColumnName("id");
        builder.Property(i => i.WebOrderId).HasColumnName("web_order_id");
        builder.Property(i => i.Kind).HasColumnName("kind").HasMaxLength(20).HasConversion<string>();
        builder.Property(i => i.ProductId).HasColumnName("product_id");
        builder.Property(i => i.Description).HasColumnName("description").HasMaxLength(250).IsRequired();
        builder.Property(i => i.SizeLabel).HasColumnName("size_label").HasMaxLength(30);
        builder.Property(i => i.Quantity).HasColumnName("quantity");
        builder.Property(i => i.QuotedPrice).HasColumnName("quoted_price").HasColumnType("decimal(10,2)");
        builder.Property(i => i.Link).HasColumnName("link").HasMaxLength(1000);
        builder.Property(i => i.Notes).HasColumnName("notes").HasMaxLength(250);

        builder.HasOne(i => i.WebOrder)
            .WithMany(o => o.Items)
            .HasForeignKey(i => i.WebOrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(i => i.Product)
            .WithMany()
            .HasForeignKey(i => i.ProductId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
