using HillyStore.Domain.Common;
using HillyStore.Domain.Enums;

namespace HillyStore.Domain.Entities;

public class StockMovement : BaseEntity
{
    public int ProductId { get; set; }
    public string? SizeLabel { get; set; }
    public StockMovementType Type { get; set; }
    /// <summary>Solo en entradas y salidas manuales.</summary>
    public StockReason? Reason { get; set; }
    public int Change { get; set; }
    public int QuantityAfter { get; set; }
    public decimal? UnitCost { get; set; }
    public int? SaleId { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Product Product { get; set; } = null!;
    public Sale? Sale { get; set; }
}
