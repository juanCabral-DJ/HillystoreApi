using HillyStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HillyStore.Infrastructure.Persistence.Configurations;

public class FaqConfiguration : IEntityTypeConfiguration<Faq>
{
    public void Configure(EntityTypeBuilder<Faq> builder)
    {
        builder.ToTable("faqs");

        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).HasColumnName("id");

        builder.Property(f => f.Question)
            .HasColumnName("question")
            .HasMaxLength(250)
            .IsRequired();

        builder.Property(f => f.Answer)
            .HasColumnName("answer")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(f => f.SortOrder)
            .HasColumnName("sort_order")
            .IsRequired();

        builder.Property(f => f.IsActive)
            .HasColumnName("is_active")
            .IsRequired();
    }
}
