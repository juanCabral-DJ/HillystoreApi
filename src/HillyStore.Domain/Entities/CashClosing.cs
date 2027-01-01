using HillyStore.Domain.Common;

namespace HillyStore.Domain.Entities;

/// <summary>Conteo del efectivo. Guarda las cifras del momento: no cambian aunque después se corrija algo.</summary>
public class CashClosing : BaseEntity
{
    public Guid? RequestId { get; set; }
    /// <summary>Momento del cierre anterior.</summary>
    public DateTime OpenedAt { get; set; }
    public DateTime ClosedAt { get; set; }
    public decimal OpeningAmount { get; set; }
    public decimal Payments { get; set; }
    public decimal Refunds { get; set; }
    public decimal Expenses { get; set; }
    public decimal Deposits { get; set; }
    public decimal Withdrawals { get; set; }
    public decimal ExpectedAmount { get; set; }
    public decimal CountedAmount { get; set; }
    /// <summary>Lo que se retira al cerrar. El resto queda para el día siguiente.</summary>
    public decimal TakenAmount { get; set; }
    public string? Notes { get; set; }
    public DateTime? VoidedAt { get; set; }
    public string? VoidReason { get; set; }

    public decimal Difference => CountedAmount - ExpectedAmount;
    public decimal LeftAmount => CountedAmount - TakenAmount;
}
