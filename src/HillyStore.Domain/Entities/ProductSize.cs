using HillyStore.Domain.Common;

namespace HillyStore.Domain.Entities;

public class ProductSize : BaseEntity
{
    public int ProductId { get; set; }
    public string Label { get; set; } = string.Empty;
    public bool InStock { get; set; } = true;
    /// <summary>Existencias; null = sin contar. Al contarla, InStock pasa a depender de la cantidad.</summary>
    public int? Quantity { get; set; }

    public Product Product { get; set; } = null!;
}
