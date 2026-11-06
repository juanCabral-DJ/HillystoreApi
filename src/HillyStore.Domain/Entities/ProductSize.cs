using HillyStore.Domain.Common;

namespace HillyStore.Domain.Entities;

public class ProductSize : BaseEntity
{
    public int ProductId { get; set; }
    public string Label { get; set; } = string.Empty;
    public bool InStock { get; set; } = true;

    public Product Product { get; set; } = null!;
}
