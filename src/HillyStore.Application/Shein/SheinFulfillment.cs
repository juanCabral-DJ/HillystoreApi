using HillyStore.Application.Catalog;
using HillyStore.Application.Common.Exceptions;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.DTOs;
using HillyStore.Application.Sales;
using HillyStore.Domain.Entities;
using HillyStore.Domain.Enums;

namespace HillyStore.Application.Shein;

/// <summary>Pasos de un encargo de Shein. Los métodos cambian las entidades; guarda quien llama.</summary>
public static class SheinFulfillment
{
    public static SheinPurchase Purchase(IReadOnlyList<(SheinOrder Order, decimal UnitCost)> items, PurchaseSheinOrdersRequest request, DateOnly purchasedOn, int maxDays)
    {
        var goods = items.Sum(x => x.UnitCost * x.Order.SaleItem.KeptQuantity);
        var units = items.Sum(x => x.Order.SaleItem.KeptQuantity);
        var purchase = new SheinPurchase
        {
            SupplierOrderNumber = Clean(request.SupplierOrderNumber),
            PurchasedOn = purchasedOn,
            ExtraCost = request.ExtraCost ?? 0
        };
        foreach (var (order, unitCost) in items)
        {
            // Si todo costó 0 no hay proporción: se reparte por unidades
            var extra = (request.ExtraCost ?? 0) * (goods > 0 ? unitCost / goods : 1m / units);
            order.SaleItem.UnitCost = Money.Round(unitCost + extra);
            order.Status = SheinStatus.Comprado;
            order.PurchasedOn = purchasedOn;
            order.PurchasedQuantity = order.SaleItem.KeptQuantity;
            order.ExpectedOn = purchasedOn.AddDays(maxDays);
            order.TrackingNumber = Clean(request.TrackingNumber);
            purchase.Orders.Add(order);
        }

        return purchase;
    }

    /// <summary>Avanza o retrocede. Al retroceder borra las fechas de los pasos que ya no cuentan.</summary>
    public static void MoveTo(SheinOrder order, SheinStatus status, DateOnly on, string? trackingNumber, string property)
    {
        if (order.Status == SheinStatus.Cancelado)
        {
            throw new ValidationException(property, $"El encargo '{order.SaleItem.Description}' está cancelado.");
        }

        if (status == SheinStatus.PorComprar)
        {
            order.PurchasedOn = null;
            order.PurchasedQuantity = 0;
            order.ExpectedOn = null;
            order.Purchase = null;
            order.PurchaseId = null;
            order.TrackingNumber = null;
        }
        else if (order.PurchasedOn is null)
        {
            throw new ValidationException(property, $"Primero registra la compra de '{order.SaleItem.Description}' con su costo.");
        }
        else if (on < order.PurchasedOn && status >= SheinStatus.Llego)
        {
            throw new ValidationException("on", "La fecha no puede ser anterior a la compra.");
        }

        if (status >= SheinStatus.Llego)
        {
            order.ArrivedOn = status == SheinStatus.Llego ? on : order.ArrivedOn ?? on;
        }
        else
        {
            order.ArrivedOn = null;
        }

        order.DeliveredOn = status == SheinStatus.Entregado ? on : null;
        order.TrackingNumber = Clean(trackingNumber) ?? order.TrackingNumber;
        order.Status = status;
    }

    /// <summary>
    /// Libera unidades que el cliente no se queda. Lo que no se recupera sigue pesando como costo.
    /// <paramref name="products"/> debe incluir la prenda de destino.
    /// </summary>
    public static void Release(IAppDbContext context, Dictionary<int, Product> products, Sale sale, SaleItem item, int quantity,
        SheinReleaseInput? release, string path)
    {
        if (item.SheinOrder?.PurchasedOn is null)
        {
            item.RecoveredQuantity += quantity; // No se llegó a comprar: no costó nada
            return;
        }

        switch (release?.Outcome)
        {
            case SheinOutcome.Inventario:
                MoveToStock(context, products, sale, item, quantity, release, path);
                item.RecoveredQuantity += quantity;
                break;
            case SheinOutcome.Reembolsado:
                item.SheinOrder.RefundedQuantity += quantity;
                item.RecoveredQuantity += quantity;
                break;
            case SheinOutcome.Perdida:
                break;
            default:
                throw new ValidationException(path, $"'{item.Description}' ya se compró: indica si pasa al inventario, se pierde o Shein devolvió el dinero.");
        }
    }

    private static void MoveToStock(IAppDbContext context, Dictionary<int, Product> products, Sale sale, SaleItem item, int quantity,
        SheinReleaseInput release, string path)
    {
        if (release.ProductId is not { } id || !products.TryGetValue(id, out var product))
        {
            throw new ValidationException(path, $"Elige la prenda del catálogo a la que pasa '{item.Description}'.");
        }

        var size = StockLedger.ResolveSize(product, release.Size, path);
        if (StockLedger.QuantityOf(product, size) is not { } current)
        {
            throw new ValidationException(path, $"Primero cuenta las existencias de '{product.Name}'.");
        }

        StockLedger.Set(context, product, size, current + quantity, StockMovementType.Entrada, path, sale,
            note: "Encargo de Shein que el cliente no se quedó", unitCost: item.UnitCost,
            reason: StockReason.DevolucionCliente);
        product.Cost ??= item.UnitCost;
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
