using HillyStore.Domain.Common;
using HillyStore.Domain.Enums;

namespace HillyStore.Domain.Entities;

/// <summary>Seguimiento de una línea de venta encargada a Shein.</summary>
public class SheinOrder : BaseEntity
{
    public int SaleItemId { get; set; }
    public SheinStatus Status { get; set; } = SheinStatus.PorComprar;
    public string? Link { get; set; }
    public int? PurchaseId { get; set; }
    public string? TrackingNumber { get; set; }
    /// <summary>Null mientras no se haya gastado dinero en él.</summary>
    public DateOnly? PurchasedOn { get; set; }
    public int PurchasedQuantity { get; set; }
    /// <summary>Unidades cuyo dinero devolvió Shein.</summary>
    public int RefundedQuantity { get; set; }
    public DateOnly? ExpectedOn { get; set; }
    public DateOnly? ArrivedOn { get; set; }
    public DateOnly? DeliveredOn { get; set; }

    public SaleItem SaleItem { get; set; } = null!;
    public SheinPurchase? Purchase { get; set; }

    public bool IsLate(DateOnly today) => Status is SheinStatus.Comprado or SheinStatus.EnCamino && ExpectedOn < today;
}
