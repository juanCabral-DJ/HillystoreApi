using HillyStore.Application.Common.Exceptions;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Domain.Entities;
using HillyStore.Domain.Enums;

namespace HillyStore.Application.Catalog;

/// <summary>Única vía para cambiar existencias: cada cambio deja su movimiento.</summary>
public static class StockLedger
{
    public const int MaxQuantity = 100_000;

    /// <summary>Busca la talla pedida. Null si la prenda no usa tallas.</summary>
    public static ProductSize? ResolveSize(Product product, string? label, string property)
    {
        var normalized = NormalizeLabel(label);
        if (product.Sizes.Count == 0)
        {
            return normalized is null
                ? null
                : throw new ValidationException(property, $"'{product.Name}' no usa tallas.");
        }

        if (normalized is null)
        {
            throw new ValidationException(property, $"Elige la talla de '{product.Name}'.");
        }

        return product.Sizes.FirstOrDefault(s => s.Label == normalized)
            ?? throw new ValidationException(property, $"'{product.Name}' no tiene la talla {normalized}.");
    }

    public static string? NormalizeLabel(string? label) =>
        string.IsNullOrWhiteSpace(label) ? null : label.Trim().ToUpperInvariant();

    public static int? QuantityOf(Product product, ProductSize? size) => size is null ? product.Quantity : size.Quantity;

    /// <summary>Fija las existencias en <paramref name="quantity"/> y registra la diferencia.</summary>
    public static void Set(IAppDbContext context, Product product, ProductSize? size, int quantity, StockMovementType type,
        string property, Sale? sale = null, string? note = null, decimal? unitCost = null, StockReason? reason = null)
    {
        if (quantity is < 0 or > MaxQuantity)
        {
            throw new ValidationException(property, $"Las existencias deben quedar entre 0 y {MaxQuantity:N0}.");
        }

        var previous = QuantityOf(product, size) ?? 0;
        if (size is null)
        {
            product.Quantity = quantity;
        }
        else
        {
            size.Quantity = quantity;
            size.InStock = quantity > 0;
        }

        context.StockMovements.Add(new StockMovement
        {
            Product = product,
            SizeLabel = size?.Label,
            Type = type,
            Reason = reason,
            Change = quantity - previous,
            QuantityAfter = quantity,
            UnitCost = unitCost,
            Sale = sale,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim()
        });
    }
}
