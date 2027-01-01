using HillyStore.Domain.Common;

namespace HillyStore.Domain.Entities;

public class SaleReturnItem : BaseEntity
{
    public int SaleReturnId { get; set; }
    public int SaleItemId { get; set; }
    public int Quantity { get; set; }
    public decimal Amount { get; set; }
    public bool IsDamaged { get; set; }

    public SaleReturn SaleReturn { get; set; } = null!;
    public SaleItem SaleItem { get; set; } = null!;
}
