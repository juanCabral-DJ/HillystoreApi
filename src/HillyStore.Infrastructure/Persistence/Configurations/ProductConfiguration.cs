using HillyStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HillyStore.Infrastructure.Persistence.Configurations;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products");

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasColumnName("id");

        builder.Property(p => p.CategoryId).HasColumnName("category_id");

        builder.Property(p => p.Name)
            .HasColumnName("name")
            .HasMaxLength(180)
            .IsRequired();

        builder.Property(p => p.Slug)
            .HasColumnName("slug")
            .HasMaxLength(200)
            .IsRequired();

        builder.HasIndex(p => p.Slug).IsUnique();

        builder.Property(p => p.Description)
            .HasColumnName("description")
            .HasColumnType("text");

        builder.Property(p => p.Price)
            .HasColumnName("price")
            .HasColumnType("decimal(10,2)")
            .IsRequired();

        builder.Property(p => p.Cost)
            .HasColumnName("cost")
            .HasColumnType("decimal(10,2)");

        builder.Property(p => p.OfferPrice)
            .HasColumnName("offer_price")
            .HasColumnType("decimal(10,2)");

        builder.Property(p => p.OfferStartsOn).HasColumnName("offer_starts_on");
        builder.Property(p => p.OfferEndsOn).HasColumnName("offer_ends_on");

        // Token de concurrencia: dos ventas a la vez no pueden llevarse la misma unidad
        builder.Property(p => p.Quantity)
            .HasColumnName("quantity")
            .IsConcurrencyToken();

        builder.Property(p => p.Audience)
            .HasColumnName("audience")
            .HasMaxLength(20)
            .HasConversion<string>()
            .IsRequired();

        builder.Property(p => p.IsAvailable)
            .HasColumnName("is_available")
            .IsRequired();

        builder.Property(p => p.IsFeatured)
            .HasColumnName("is_featured")
            .IsRequired();

        builder.Property(p => p.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(p => p.UpdatedAt)
            .HasColumnName("updated_at")
            .IsRequired();

        builder.HasOne(p => p.Category)
            .WithMany(c => c.Products)
            .HasForeignKey(p => p.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => p.CategoryId);
        builder.HasIndex(p => p.Audience);
        builder.HasIndex(p => p.IsAvailable);
        builder.HasIndex(p => p.IsFeatured);
    }
}
