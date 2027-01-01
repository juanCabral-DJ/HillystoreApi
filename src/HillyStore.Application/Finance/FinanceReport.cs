using HillyStore.Application.Common;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.DTOs;
using HillyStore.Application.Sales;
using HillyStore.Domain.Entities;
using HillyStore.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HillyStore.Application.Finance;

/// <summary>Movimientos de dinero y mercancía de un rango, cargados una vez para calcular varios períodos.</summary>
public sealed class FinanceReport
{
    private const int MaxDailyPoints = 31;
    private const int MaxWeeklyDays = 182;
    private const int DaysPerWeek = 7;

    private List<Sale> _sales = [];
    private List<Sale> _cancelled = [];
    private List<SalePayment> _payments = [];
    private List<SaleRefund> _refunds = [];
    private List<Expense> _expenses = [];
    private List<StockMovement> _movements = [];
    private List<SheinOrder> _sheinPurchases = [];

    public static async Task<FinanceReport> LoadAsync(IAppDbContext context, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var range = new FinancePeriod(from, to);
        var (start, end) = (range.StartUtc, range.EndUtc);
        return new FinanceReport
        {
            _sales = await context.Sales.AsNoTracking().Include(s => s.Items)
                .Where(s => s.CancelledAt == null && s.SoldAt >= start && s.SoldAt < end)
                .ToListAsync(cancellationToken),
            _cancelled = await context.Sales.AsNoTracking().Include(s => s.Items).ThenInclude(i => i.SheinOrder)
                .Where(s => s.CancelledAt >= start && s.CancelledAt < end
                    && (s.PaidAmount > 0 || s.Items.Any(i => i.SheinOrder != null && i.SheinOrder.PurchasedOn != null)))
                .ToListAsync(cancellationToken),
            _payments = await context.SalePayments.AsNoTracking()
                .Where(p => p.VoidedAt == null && p.PaidAt >= start && p.PaidAt < end)
                .ToListAsync(cancellationToken),
            _refunds = await context.SaleRefunds.AsNoTracking()
                .Where(r => r.RefundedAt >= start && r.RefundedAt < end)
                .ToListAsync(cancellationToken),
            _expenses = await context.Expenses.AsNoTracking()
                .Where(e => e.VoidedAt == null && e.SpentOn >= from && e.SpentOn <= to)
                .ToListAsync(cancellationToken),
            _movements = await context.StockMovements.AsNoTracking()
                .Where(m => m.CreatedAt >= start && m.CreatedAt < end
                    && (m.Type == StockMovementType.Salida || m.Reason == StockReason.Encontrada || m.Reason == StockReason.Compra))
                .ToListAsync(cancellationToken),
            _sheinPurchases = await context.SheinOrders.AsNoTracking().Include(o => o.SaleItem)
                .Where(o => o.PurchasedOn >= from && o.PurchasedOn <= to)
                .ToListAsync(cancellationToken)
        };
    }

    public FinanceFiguresDto Figures(FinancePeriod period)
    {
        var sales = _sales.Where(s => period.Contains(StoreClock.DayOf(s.SoldAt))).ToList();
        var items = sales.SelectMany(s => s.Items, (sale, item) => (sale, item)).ToList();
        var payments = _payments.Where(p => period.Contains(StoreClock.DayOf(p.PaidAt))).ToList();
        var refunds = _refunds.Where(r => period.Contains(StoreClock.DayOf(r.RefundedAt))).ToList();
        var movements = _movements.Where(m => period.Contains(StoreClock.DayOf(m.CreatedAt))).ToList();
        // Lo devuelto al proveedor no es una pérdida
        var losses = movements.Where(m => m.Reason is not (StockReason.Compra or StockReason.DevolucionProveedor)).ToList();

        decimal CollectedBy(PaymentMethod method) =>
            payments.Where(p => p.Method == method).Sum(p => p.Amount) - refunds.Where(r => r.Method == method).Sum(r => r.Amount);

        var sold = sales.Sum(s => s.Total);
        var cost = items.Sum(x => SaleMath.Cost(x.item) ?? 0);
        var cancelled = _cancelled.Where(s => period.Contains(StoreClock.DayOf(s.CancelledAt!.Value))).ToList();
        var retained = cancelled.Sum(s => s.PaidAmount);
        // Encargos comprados de ventas anuladas que ni pasaron al inventario ni reembolsó Shein
        var lostOrders = cancelled.SelectMany(s => s.Items).Where(i => i.SheinOrder?.PurchasedOn is not null).Sum(i => SaleMath.Cost(i) ?? 0);
        var expenses = _expenses.Where(e => period.Contains(e.SpentOn)).Sum(e => e.Amount);
        var stockLosses = losses.Sum(m => -m.Change * (m.UnitCost ?? 0)) + lostOrders;
        var purchases = movements.Where(m => m.Reason is StockReason.Compra or StockReason.DevolucionProveedor).Sum(m => m.Change * (m.UnitCost ?? 0));
        var sheinPurchases = _sheinPurchases.Where(o => period.Contains(o.PurchasedOn!.Value))
            .Sum(o => (o.PurchasedQuantity - o.RefundedQuantity) * (o.SaleItem.UnitCost ?? 0));
        var (cash, transfer) = (CollectedBy(PaymentMethod.Efectivo), CollectedBy(PaymentMethod.Transferencia));

        var uncosted = items.Where(x => SaleMath.Cost(x.item) is null).ToList();
        var missing = new MissingCostDto(
            uncosted.Select(x => x.sale.Id).Distinct().Count(),
            uncosted.Sum(x => x.item.Quantity - x.item.RecoveredQuantity),
            Money.Round(uncosted.Sum(x => SaleMath.NetRevenue(x.sale, x.item))),
            losses.Where(m => m.UnitCost is null && m.Change < 0).Sum(m => -m.Change));

        return new FinanceFiguresDto(
            sales.Count,
            sold,
            cash + transfer,
            cash,
            transfer,
            refunds.Sum(r => r.Amount),
            cost,
            sold - cost,
            retained,
            expenses,
            stockLosses,
            sold - cost + retained - expenses - stockLosses,
            purchases,
            sheinPurchases,
            cash + transfer - expenses - purchases - sheinPurchases,
            Discounts(items),
            missing,
            missing is { Units: 0, LostUnits: 0 });
    }

    public List<ExpenseByCategoryDto> ExpensesByCategory(FinancePeriod period) =>
        _expenses.Where(e => period.Contains(e.SpentOn))
            .GroupBy(e => e.Category)
            .Select(g => new ExpenseByCategoryDto(g.Key, g.Sum(e => e.Amount)))
            .OrderByDescending(e => e.Amount)
            .ToList();

    /// <summary>Puntos para el gráfico, incluidos los días sin movimiento.</summary>
    public (FinanceInterval Interval, List<FinancePointDto> Points) Series(FinancePeriod period)
    {
        var interval = period.Days <= MaxDailyPoints ? FinanceInterval.Dia
            : period.Days <= MaxWeeklyDays ? FinanceInterval.Semana
            : FinanceInterval.Mes;

        DateOnly BucketOf(DateOnly day)
        {
            var start = interval switch
            {
                FinanceInterval.Dia => day,
                FinanceInterval.Semana => period.From.AddDays((day.DayNumber - period.From.DayNumber) / DaysPerWeek * DaysPerWeek),
                _ => new DateOnly(day.Year, day.Month, 1)
            };
            return start < period.From ? period.From : start;
        }

        Dictionary<DateOnly, decimal> Totals<T>(IEnumerable<T> source, Func<T, DateOnly> day, Func<T, decimal> amount) =>
            source.Where(x => period.Contains(day(x))).GroupBy(x => BucketOf(day(x))).ToDictionary(g => g.Key, g => g.Sum(amount));

        var sold = Totals(_sales, s => StoreClock.DayOf(s.SoldAt), s => s.Total);
        var paid = Totals(_payments, p => StoreClock.DayOf(p.PaidAt), p => p.Amount);
        var refunded = Totals(_refunds, r => StoreClock.DayOf(r.RefundedAt), r => r.Amount);
        var spent = Totals(_expenses, e => e.SpentOn, e => e.Amount);

        var points = Enumerable.Range(0, period.Days)
            .Select(offset => BucketOf(period.From.AddDays(offset)))
            .Distinct()
            .Select(start => new FinancePointDto(
                start,
                sold.GetValueOrDefault(start),
                paid.GetValueOrDefault(start) - refunded.GetValueOrDefault(start),
                spent.GetValueOrDefault(start)))
            .ToList();
        return (interval, points);
    }

    public List<TopProductDto> TopProducts(int count) =>
        _sales.SelectMany(s => s.Items, (sale, item) => (sale, item))
            .Where(x => x.item.Kind == SaleItemKind.Inventario && x.item.KeptQuantity > 0)
            // Las prendas borradas ya no tienen id: se agrupan por nombre
            .GroupBy(x => (x.item.ProductId, Name: x.item.ProductId is null ? x.item.Description : null))
            .Select(g =>
            {
                var revenue = g.Sum(x => SaleMath.NetRevenue(x.sale, x.item));
                decimal? cost = g.All(x => SaleMath.Cost(x.item) is not null) ? g.Sum(x => SaleMath.Cost(x.item)!.Value) : null;
                return new TopProductDto(
                    g.Key.ProductId,
                    g.OrderByDescending(x => x.item.Id).First().item.Description,
                    g.Sum(x => x.item.KeptQuantity),
                    Money.Round(revenue),
                    cost is null ? null : Money.Round(revenue - cost.Value));
            })
            .OrderByDescending(p => p.Units)
            .ThenByDescending(p => p.Revenue)
            .Take(count)
            .ToList();

    private static DiscountTotalsDto Discounts(List<(Sale sale, SaleItem item)> items)
    {
        // Solo cuenta lo que el cliente conservó
        static decimal Kept(SaleItem item) => (decimal)item.KeptQuantity / item.Quantity;

        decimal OrderDiscount(bool loyalty) => Money.Round(items
            .Where(x => x.sale.StampsSpent > 0 == loyalty)
            .Sum(x => x.item.Total * Kept(x.item) * SaleMath.OrderDiscountRate(x.sale)));

        var offers = items.Sum(x => (x.item.RegularPrice - x.item.UnitPrice) * x.item.KeptQuantity);
        var perItem = Money.Round(items.Sum(x => x.item.DiscountAmount * Kept(x.item)));
        var (orders, loyalty) = (OrderDiscount(false), OrderDiscount(true));
        return new DiscountTotalsDto(offers, perItem, orders, loyalty, offers + perItem + orders + loyalty);
    }
}
