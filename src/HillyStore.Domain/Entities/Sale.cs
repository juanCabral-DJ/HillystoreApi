using HillyStore.Domain.Common;
using HillyStore.Domain.Enums;

namespace HillyStore.Domain.Entities;

public class Sale : BaseEntity
{
    public int? CustomerId { get; set; }
    /// <summary>Identificador que genera el cliente para no duplicar la venta si se reenvía.</summary>
    public Guid? RequestId { get; set; }
    public DateTime SoldAt { get; set; } = DateTime.UtcNow;
    /// <summary>Suma de las líneas con sus descuentos ya aplicados.</summary>
    public decimal Subtotal { get; set; }
    /// <summary>Descuento sobre el total, incluida la recompensa de fidelidad.</summary>
    public decimal DiscountAmount { get; set; }
    /// <summary>Valor de las prendas devueltas.</summary>
    public decimal ReturnedAmount { get; set; }
    /// <summary>Subtotal − descuento − devoluciones.</summary>
    public decimal Total { get; set; }
    /// <summary>Dinero que la tienda conserva: abonos no anulados menos reembolsos.</summary>
    public decimal PaidAmount { get; set; }
    public decimal RefundedAmount { get; set; }
    public int StampsEarned { get; set; }
    public int StampsSpent { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }

    public Customer? Customer { get; set; }
    public ICollection<SaleItem> Items { get; set; } = new List<SaleItem>();
    public ICollection<SalePayment> Payments { get; set; } = new List<SalePayment>();
    public ICollection<SaleReturn> Returns { get; set; } = new List<SaleReturn>();
    public ICollection<SaleRefund> Refunds { get; set; } = new List<SaleRefund>();

    public decimal Balance => CancelledAt is null ? Total - PaidAmount : 0;

    public SaleStatus Status => CancelledAt is not null ? SaleStatus.Anulada
        : PaidAmount >= Total ? SaleStatus.Pagada
        : SaleStatus.Pendiente;
}
