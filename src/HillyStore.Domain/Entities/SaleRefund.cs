using HillyStore.Domain.Common;
using HillyStore.Domain.Enums;

namespace HillyStore.Domain.Entities;

/// <summary>Dinero devuelto al cliente, por anulación o por devolución parcial.</summary>
public class SaleRefund : BaseEntity
{
    public int SaleId { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public DateTime RefundedAt { get; set; } = DateTime.UtcNow;

    public Sale Sale { get; set; } = null!;
}
