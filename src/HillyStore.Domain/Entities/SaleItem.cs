using HillyStore.Domain.Common;
using HillyStore.Domain.Enums;

namespace HillyStore.Domain.Entities;

/// <summary>Línea de venta. Copia nombre, precio y costo: no cambia aunque la prenda se edite o se borre.</summary>
public class SaleItem : BaseEntity
{
    public int SaleId { get; set; }
    public SaleItemKind Kind { get; set; }
    public int? ProductId { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? SizeLabel { get; set; }
    public int Quantity { get; set; }
    /// <summary>Precio normal, antes de la oferta.</summary>
    public decimal RegularPrice { get; set; }
    /// <summary>Precio cobrado por unidad, antes del descuento de la línea.</summary>
    public decimal UnitPrice { get; set; }
    public decimal? UnitCost { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal Total { get; set; }
    /// <summary>False si la prenda no estaba contada: al anular no hay nada que devolver.</summary>
    public bool StockDeducted { get; set; }

    public Sale Sale { get; set; } = null!;
    public Product? Product { get; set; }
}
