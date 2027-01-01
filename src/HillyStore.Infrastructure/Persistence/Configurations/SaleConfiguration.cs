using HillyStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HillyStore.Infrastructure.Persistence.Configurations;

public class SaleConfiguration : IEntityTypeConfiguration<Sale>
{
    public void Configure(EntityTypeBuilder<Sale> builder)
    {
        builder.ToTable("sales");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).HasColumnName("id");
        builder.Property(s => s.CustomerId).HasColumnName("customer_id");
        builder.Property(s => s.RequestId).HasColumnName("request_id");
        builder.Property(s => s.SoldAt).HasColumnName("sold_at");
        builder.Property(s => s.Subtotal).HasColumnName("subtotal").HasColumnType("decimal(12,2)");
        builder.Property(s => s.DiscountAmount).HasColumnName("discount_amount").HasColumnType("decimal(12,2)");
        builder.Property(s => s.Total).HasColumnName("total").HasColumnType("decimal(12,2)");
        builder.Property(s => s.RefundedAmount).HasColumnName("refunded_amount").HasColumnType("decimal(12,2)");
        builder.Property(s => s.StampsEarned).HasColumnName("stamps_earned");
        builder.Property(s => s.StampsSpent).HasColumnName("stamps_spent");
        builder.Property(s => s.Notes).HasColumnName("notes").HasMaxLength(500);
        builder.Property(s => s.CreatedAt).HasColumnName("created_at");
        builder.Property(s => s.CancelReason).HasColumnName("cancel_reason").HasMaxLength(250);

        // Tokens de concurrencia: ni abonos simultáneos por encima del total ni abonos a una venta que se está anulando
        builder.Property(s => s.ReturnedAmount)
            .HasColumnName("returned_amount")
            .HasColumnType("decimal(12,2)")
            .IsConcurrencyToken();
        builder.Property(s => s.PaidAmount)
            .HasColumnName("paid_amount")
            .HasColumnType("decimal(12,2)")
            .IsConcurrencyToken();
        builder.Property(s => s.CancelledAt)
            .HasColumnName("cancelled_at")
            .IsConcurrencyToken();

        builder.HasOne(s => s.Customer)
            .WithMany(c => c.Sales)
            .HasForeignKey(s => s.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => s.RequestId).IsUnique();
        builder.HasIndex(s => s.SoldAt);
    }
}
