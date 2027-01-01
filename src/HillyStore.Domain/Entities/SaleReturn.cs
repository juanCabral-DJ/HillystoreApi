using HillyStore.Domain.Common;

namespace HillyStore.Domain.Entities;

/// <summary>Devolución de parte de una venta.</summary>
public class SaleReturn : BaseEntity
{
    public int SaleId { get; set; }
    public Guid? RequestId { get; set; }
    /// <summary>Valor descontado del total de la venta.</summary>
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Sale Sale { get; set; } = null!;
    public ICollection<SaleReturnItem> Items { get; set; } = new List<SaleReturnItem>();
}
