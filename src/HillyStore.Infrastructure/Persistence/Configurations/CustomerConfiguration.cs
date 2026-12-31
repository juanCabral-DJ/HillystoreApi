using HillyStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HillyStore.Infrastructure.Persistence.Configurations;

public class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("customers");

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("id");

        builder.Property(c => c.Name)
            .HasColumnName("name")
            .HasMaxLength(120)
            .IsRequired();

        builder.Property(c => c.Phone)
            .HasColumnName("phone")
            .HasMaxLength(15);

        builder.HasIndex(c => c.Phone).IsUnique();

        // Token de concurrencia: una tarjeta completa no se canjea dos veces
        builder.Property(c => c.Stamps)
            .HasColumnName("stamps")
            .IsConcurrencyToken();

        builder.Property(c => c.CreatedAt).HasColumnName("created_at");
    }
}
