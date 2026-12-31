using HillyStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HillyStore.Infrastructure.Persistence.Configurations;

public class ProductSizeConfiguration : IEntityTypeConfiguration<ProductSize>
{
    public void Configure(EntityTypeBuilder<ProductSize> builder)
    {
        builder.ToTable("product_sizes");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).HasColumnName("id");

        builder.Property(s => s.ProductId).HasColumnName("product_id");

        builder.Property(s => s.Label)
            .HasColumnName("label")
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(s => s.InStock)
            .HasColumnName("in_stock")
            .IsRequired();

        builder.Property(s => s.Quantity)
            .HasColumnName("quantity")
            .IsConcurrencyToken();

        builder.HasOne(s => s.Product)
            .WithMany(p => p.Sizes)
            .HasForeignKey(s => s.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(s => new { s.ProductId, s.Label }).IsUnique();
    }
}
