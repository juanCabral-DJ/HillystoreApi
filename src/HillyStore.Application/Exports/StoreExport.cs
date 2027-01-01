using HillyStore.Application.Common;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.DTOs;
using HillyStore.Application.Finance;
using HillyStore.Application.Sales;
using HillyStore.Domain.Entities;
using HillyStore.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HillyStore.Application.Exports;

/// <summary>Hojas del libro de Excel. Deudas e inventario son siempre los de hoy.</summary>
public static class StoreExport
{
    public static async Task<List<SheetData>> BuildAsync(IAppDbContext context, FinancePeriod period, CancellationToken cancellationToken)
    {
        var (start, end) = (period.StartUtc, period.EndUtc);
        var report = await FinanceReport.LoadAsync(context, period.From, period.To, cancellationToken);
        var sales = await context.Sales.AsNoTracking().Include(s => s.Customer).Include(s => s.Items)
            .Where(s => s.SoldAt >= start && s.SoldAt < end)
            .OrderBy(s => s.SoldAt).ThenBy(s => s.Id)
            .ToListAsync(cancellationToken);
        var payments = await context.SalePayments.AsNoTracking().Include(p => p.Sale.Customer)
            .Where(p => p.VoidedAt == null && p.PaidAt >= start && p.PaidAt < end)
            .ToListAsync(cancellationToken);
        var refunds = await context.SaleRefunds.AsNoTracking().Include(r => r.Sale.Customer)
            .Where(r => r.RefundedAt >= start && r.RefundedAt < end)
            .ToListAsync(cancellationToken);
        var expenses = await context.Expenses.AsNoTracking()
            .Where(e => e.VoidedAt == null && e.SpentOn >= period.From && e.SpentOn <= period.To)
            .OrderBy(e => e.SpentOn).ThenBy(e => e.Id)
            .ToListAsync(cancellationToken);
        var debts = await context.Sales.AsNoTracking().Include(s => s.Customer)
            .Where(SaleExtensions.HasBalance)
            .OrderBy(s => s.SoldAt).ThenBy(s => s.Id)
            .ToListAsync(cancellationToken);
        var products = await context.Products.AsNoTracking().Include(p => p.Category).Include(p => p.Sizes)
            .OrderBy(p => p.Name).ThenBy(p => p.Id)
            .ToListAsync(cancellationToken);

        return
        [
            Summary(period, report.Figures(period)),
            Sales(sales),
            Items(sales),
            Collected(payments, refunds),
            new("Gastos", ["Fecha", "Categoría", "Descripción", "Método", "Monto"],
                expenses.Select(e => new object?[] { e.SpentOn, e.Category.ToString(), e.Description, e.Method.ToString(), e.Amount }).ToList()),
            new("Por cobrar", ["Venta", "Fecha", "Cliente", "Teléfono", "Total", "Pagado", "Pendiente"],
                debts.Select(s => new object?[] { s.Id, StoreClock.DayOf(s.SoldAt), s.Customer?.Name, s.Customer?.Phone, s.Total, s.PaidAmount, s.Balance }).ToList()),
            Inventory(products)
        ];
    }

    private static SheetData Summary(FinancePeriod period, FinanceFiguresDto f) => new("Resumen", ["Concepto", "Valor"],
    [
        ["Desde", period.From],
        ["Hasta", period.To],
        ["Ventas", f.SaleCount],
        ["Vendido", f.Sold],
        ["Costo de lo vendido", f.CostOfSales],
        ["Ganancia bruta", f.GrossProfit],
        ["Abonos retenidos de ventas anuladas", f.RetainedDeposits],
        ["Gastos", f.Expenses],
        ["Mercancía perdida", f.StockLosses],
        ["Ganancia neta", f.NetProfit],
        ["Cobrado en efectivo", f.CollectedCash],
        ["Cobrado por transferencia", f.CollectedTransfer],
        ["Compras de mercancía", f.StockPurchases],
        ["Compras a Shein", f.SheinPurchases],
        ["Ventas sin costo registrado", f.MissingCost.Sales]
    ]);

    private static SheetData Sales(List<Sale> sales) => new("Ventas",
        ["Venta", "Fecha", "Cliente", "Teléfono", "Estado", "Subtotal", "Descuento", "Devuelto", "Total", "Pagado", "Pendiente"],
        sales.Select(s => new object?[]
        {
            s.Id, StoreClock.DayOf(s.SoldAt), s.Customer?.Name, s.Customer?.Phone, s.Status.ToString(),
            s.Subtotal, s.DiscountAmount, s.ReturnedAmount, s.Total, s.PaidAmount, s.Balance
        }).ToList());

    private static SheetData Items(List<Sale> sales) => new("Prendas vendidas",
        ["Venta", "Fecha", "Tipo", "Prenda", "Talla", "Cantidad", "Devueltas", "Precio", "Costo", "Vendido", "Ganancia"],
        sales.Where(s => s.CancelledAt is null).SelectMany(s => s.Items.OrderBy(i => i.Id).Select(i =>
        {
            var revenue = SaleMath.NetRevenue(s, i);
            return new object?[]
            {
                s.Id, StoreClock.DayOf(s.SoldAt), i.Kind.ToString(), i.Description, i.SizeLabel, i.Quantity, i.ReturnedQuantity,
                i.UnitPrice, i.UnitCost, Money.Round(revenue), SaleMath.Cost(i) is { } cost ? Money.Round(revenue - cost) : null
            };
        })).ToList());

    private static SheetData Collected(List<SalePayment> payments, List<SaleRefund> refunds) => new("Cobros",
        ["Fecha", "Venta", "Cliente", "Tipo", "Método", "Monto"],
        payments.Select(p => (At: p.PaidAt, p.Sale, Type: "Abono", p.Method, p.Amount))
            .Concat(refunds.Select(r => (At: r.RefundedAt, r.Sale, Type: "Reembolso", r.Method, Amount: -r.Amount)))
            .OrderBy(x => x.At)
            .Select(x => new object?[] { StoreClock.DayOf(x.At), x.Sale.Id, x.Sale.Customer?.Name, x.Type, x.Method.ToString(), x.Amount })
            .ToList());

    private static SheetData Inventory(List<Product> products) => new("Inventario",
        ["Prenda", "Categoría", "Talla", "Cantidad", "Costo", "Precio", "Valor al costo"],
        products.SelectMany(p => p.Sizes.Count == 0
                ? [Row(p, null, p.Quantity)]
                : p.Sizes.OrderBy(s => s.Id).Select(s => Row(p, s.Label, s.Quantity)))
            .ToList());

    private static object?[] Row(Product p, string? size, int? quantity) =>
        [p.Name, p.Category.Name, size, quantity, p.Cost, p.Price, quantity * p.Cost];
}
