using HillyStore.Domain.Common;
using HillyStore.Domain.Enums;

namespace HillyStore.Domain.Entities;

/// <summary>Efectivo que entra o sale de la caja sin ser venta ni gasto: retiros, cambio, compra de mercancía.</summary>
public class CashMovement : BaseEntity
{
    public Guid? RequestId { get; set; }
    public CashMovementType Type { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? VoidedAt { get; set; }
}
