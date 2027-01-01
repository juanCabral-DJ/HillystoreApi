using HillyStore.Domain.Common;
using HillyStore.Domain.Enums;

namespace HillyStore.Domain.Entities;

public class WebOrderItem : BaseEntity
{
    public int WebOrderId { get; set; }
    public SaleItemKind Kind { get; set; }
    public int? ProductId { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? SizeLabel { get; set; }
    public int Quantity { get; set; }
    /// <summary>Precio que vio el cliente; null en encargos de Shein.</summary>
    public decimal? QuotedPrice { get; set; }
    public string? Link { get; set; }
    public string? Notes { get; set; }

    public WebOrder WebOrder { get; set; } = null!;
    public Product? Product { get; set; }
}
