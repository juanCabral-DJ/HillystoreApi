using HillyStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HillyStore.Infrastructure.Persistence.Configurations;

public class RecurringExpenseConfiguration : IEntityTypeConfiguration<RecurringExpense>
{
    public void Configure(EntityTypeBuilder<RecurringExpense> builder)
    {
        builder.ToTable("recurring_expenses");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id");
        builder.Property(e => e.Amount).HasColumnName("amount").HasColumnType("decimal(12,2)");
        builder.Property(e => e.Category).HasColumnName("category").HasMaxLength(20).HasConversion<string>();
        builder.Property(e => e.Method).HasColumnName("method").HasMaxLength(20).HasConversion<string>();
        builder.Property(e => e.Description).HasColumnName("description").HasMaxLength(250);
        builder.Property(e => e.DayOfMonth).HasColumnName("day_of_month");
        builder.Property(e => e.IsActive).HasColumnName("is_active");

        // Token de concurrencia: dos procesos a la vez no generan el mismo mes
        builder.Property(e => e.NextDueOn)
            .HasColumnName("next_due_on")
            .IsConcurrencyToken();
    }
}
