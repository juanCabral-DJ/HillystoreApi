using HillyStore.Application.Catalog;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Domain.Entities;
using HillyStore.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HillyStore.Application.Sales;

/// <summary>Devuelve al inventario prendas vendidas.</summary>
public static class SaleRestock
{
    /// <param name="sheinTargets">Prendas que reciben encargos de Shein no entregados.</param>
    public static async Task<Dictionary<int, Product>> LoadProductsAsync(IAppDbContext context, IEnumerable<SaleItem> items,
        IEnumerable<int?> sheinTargets, CancellationToken cancellationToken)
    {
        var ids = items.Select(i => i.ProductId).Concat(sheinTargets).OfType<int>().Distinct().ToList();
        return await context.Products.Include(p => p.Sizes).Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, cancellationToken);
    }

    /// <summary>False si no hay existencias que ajustar: la prenda se borró, no estaba contada o es de Shein.</summary>
    /// <param name="isDamaged">Entra y sale en el momento: queda como pérdida y no vuelve a la venta.</param>
    public static bool Return(IAppDbContext context, Dictionary<int, Product> products, Sale sale, SaleItem item, int quantity,
        StockMovementType type, bool isDamaged = false)
    {
        if (!item.StockDeducted || item.ProductId is not { } productId || !products.TryGetValue(productId, out var product))
        {
            return false;
        }

        ProductSize? size = null;
        if (item.SizeLabel is not null)
        {
            size = product.Sizes.FirstOrDefault(s => s.Label == item.SizeLabel);
            if (size is null)
            {
                // La talla se quitó del catálogo después de venderla: vuelve con la prenda devuelta
                size = new ProductSize { Label = item.SizeLabel };
                product.Sizes.Add(size);
            }
        }
        else if (product.Sizes.Count > 0)
        {
            return false; // La prenda pasó a usar tallas y no se sabe a cuál pertenece: se ajusta con un conteo
        }

        var current = StockLedger.QuantityOf(product, size) ?? 0;
        StockLedger.Set(context, product, size, current + quantity, type, "items", sale, unitCost: item.UnitCost);
        if (isDamaged)
        {
            StockLedger.Set(context, product, size, current, StockMovementType.Salida, "items", sale,
                note: "Devuelta dañada", unitCost: item.UnitCost, reason: StockReason.Danada);
        }

        return true;
    }
}
