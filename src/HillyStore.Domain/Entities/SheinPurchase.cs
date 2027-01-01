using HillyStore.Domain.Common;

namespace HillyStore.Domain.Entities;

/// <summary>Un pedido hecho a Shein con los encargos de uno o varios clientes.</summary>
public class SheinPurchase : BaseEntity
{
    public string? SupplierOrderNumber { get; set; }
    public DateOnly PurchasedOn { get; set; }
    /// <summary>Envío, impuestos y aduana, ya repartidos en el costo de los encargos.</summary>
    public decimal ExtraCost { get; set; }

    public ICollection<SheinOrder> Orders { get; set; } = new List<SheinOrder>();
}
