using HillyStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HillyStore.Infrastructure.Persistence.Configurations;

public class CashMovementConfiguration : IEntityTypeConfiguration<CashMovement>
{
    public void Configure(EntityTypeBuilder<CashMovement> builder)
    {
        builder.ToTable("cash_movements");

        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).HasColumnName("id");
        builder.Property(m => m.RequestId).HasColumnName("request_id");
        builder.Property(m => m.Type).HasColumnName("type").HasMaxLength(20).HasConversion<string>();
        builder.Property(m => m.Amount).HasColumnName("amount").HasColumnType("decimal(12,2)");
        builder.Property(m => m.Reason).HasColumnName("reason").HasMaxLength(250).IsRequired();
        builder.Property(m => m.CreatedAt).HasColumnName("created_at");
        builder.Property(m => m.VoidedAt).HasColumnName("voided_at");

        builder.HasIndex(m => m.RequestId).IsUnique();
        builder.HasIndex(m => m.CreatedAt);
    }
}

public class CashClosingConfiguration : IEntityTypeConfiguration<CashClosing>
{
    public void Configure(EntityTypeBuilder<CashClosing> builder)
    {
        builder.ToTable("cash_closings");

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("id");
        builder.Property(c => c.RequestId).HasColumnName("request_id");
        builder.Property(c => c.OpenedAt).HasColumnName("opened_at");
        builder.Property(c => c.ClosedAt).HasColumnName("closed_at");
        builder.Property(c => c.OpeningAmount).HasColumnName("opening_amount").HasColumnType("decimal(12,2)");
        builder.Property(c => c.Payments).HasColumnName("payments").HasColumnType("decimal(12,2)");
        builder.Property(c => c.Refunds).HasColumnName("refunds").HasColumnType("decimal(12,2)");
        builder.Property(c => c.Expenses).HasColumnName("expenses").HasColumnType("decimal(12,2)");
        builder.Property(c => c.Deposits).HasColumnName("deposits").HasColumnType("decimal(12,2)");
        builder.Property(c => c.Withdrawals).HasColumnName("withdrawals").HasColumnType("decimal(12,2)");
        builder.Property(c => c.ExpectedAmount).HasColumnName("expected_amount").HasColumnType("decimal(12,2)");
        builder.Property(c => c.CountedAmount).HasColumnName("counted_amount").HasColumnType("decimal(12,2)");
        builder.Property(c => c.TakenAmount).HasColumnName("taken_amount").HasColumnType("decimal(12,2)");
        builder.Property(c => c.Notes).HasColumnName("notes").HasMaxLength(500);
        builder.Property(c => c.VoidedAt).HasColumnName("voided_at");
        builder.Property(c => c.VoidReason).HasColumnName("void_reason").HasMaxLength(250);

        builder.HasIndex(c => c.RequestId).IsUnique();
        // Dos cierres simultáneos partirían del mismo cierre anterior: solo entra uno
        builder.HasIndex(c => c.OpenedAt).IsUnique().HasFilter("voided_at IS NULL");
    }
}
