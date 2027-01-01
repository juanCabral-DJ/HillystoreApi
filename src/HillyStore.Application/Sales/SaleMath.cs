using HillyStore.Domain.Entities;

namespace HillyStore.Application.Sales;

/// <summary>Reparto del descuento sobre el total entre las líneas de una venta.</summary>
public static class SaleMath
{
    /// <summary>Parte del subtotal que se descontó: 0,1 = 10 %.</summary>
    public static decimal OrderDiscountRate(Sale sale) => sale.Subtotal == 0 ? 0 : sale.DiscountAmount / sale.Subtotal;

    /// <summary>Lo que el cliente paga por <paramref name="units"/> unidades de la línea, con todos los descuentos.</summary>
    public static decimal ValueOf(Sale sale, SaleItem item, int units) =>
        item.Total * (1 - OrderDiscountRate(sale)) * units / item.Quantity;

    public static decimal NetRevenue(Sale sale, SaleItem item) => ValueOf(sale, item, item.KeptQuantity);

    /// <summary>Costo que carga la línea. Null si hay unidades y no se conoce.</summary>
    public static decimal? Cost(SaleItem item)
    {
        var units = item.Quantity - item.RecoveredQuantity;
        return units == 0 ? 0 : item.UnitCost * units;
    }
}
