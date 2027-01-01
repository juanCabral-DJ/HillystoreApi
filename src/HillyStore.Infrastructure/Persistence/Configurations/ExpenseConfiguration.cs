using HillyStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HillyStore.Infrastructure.Persistence.Configurations;

public class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
{
    public void Configure(EntityTypeBuilder<Expense> builder)
    {
        builder.ToTable("expenses");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id");
        builder.Property(e => e.RequestId).HasColumnName("request_id");
        builder.Property(e => e.RecurringExpenseId).HasColumnName("recurring_expense_id");
        builder.Property(e => e.SpentOn).HasColumnName("spent_on");
        builder.Property(e => e.Amount).HasColumnName("amount").HasColumnType("decimal(12,2)");
        builder.Property(e => e.Category).HasColumnName("category").HasMaxLength(20).HasConversion<string>();
        builder.Property(e => e.Method).HasColumnName("method").HasMaxLength(20).HasConversion<string>();
        builder.Property(e => e.Description).HasColumnName("description").HasMaxLength(250);
        builder.Property(e => e.CreatedAt).HasColumnName("created_at");
        builder.Property(e => e.VoidedAt).HasColumnName("voided_at");
        builder.Property(e => e.VoidReason).HasColumnName("void_reason").HasMaxLength(250);

        // Quitar un gasto fijo no borra lo que ya se pagó
        builder.HasOne(e => e.RecurringExpense)
            .WithMany()
            .HasForeignKey(e => e.RecurringExpenseId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(e => e.RequestId).IsUnique();
        builder.HasIndex(e => e.SpentOn);
    }
}
