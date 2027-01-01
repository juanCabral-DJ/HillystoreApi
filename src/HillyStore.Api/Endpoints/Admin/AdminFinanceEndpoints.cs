using HillyStore.Application.Catalog;
using HillyStore.Application.Common;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.DTOs;
using HillyStore.Application.Finance;
using HillyStore.Application.Sales;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HillyStore.Api.Endpoints.Admin;

public static class AdminFinanceEndpoints
{
    private const int MaxListSize = 50;
    private const int MaxIdleDays = 730;

    public static RouteGroupBuilder MapAdminFinanceEndpoints(this RouteGroupBuilder group)
    {
        var finance = group.MapGroup("/finance").WithTags("Admin - Salud Financiera");

        finance.MapGet("/summary", GetSummary)
            .WithName("GetFinanceSummary")
            .WithSummary("Ventas, cobros, gastos y ganancia del período, comparados con el anterior")
            .Produces<FinanceSummaryDto>();

        finance.MapGet("/top-products", GetTopProducts)
            .WithName("GetTopProducts")
            .WithSummary("Prendas más vendidas del período")
            .Produces<IReadOnlyList<TopProductDto>>();

        finance.MapGet("/idle-products", GetIdleProducts)
            .WithName("GetIdleProducts")
            .WithSummary("Prendas con existencias que llevan tiempo sin venderse")
            .Produces<IReadOnlyList<IdleProductDto>>();

        return group;
    }

    private static async Task<IResult> GetSummary(
        [AsParameters] FinancePeriodParams request,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var today = StoreClock.Today;
        var period = FinancePeriod.Resolve(request, today);
        var previous = period.Previous();
        var report = await FinanceReport.LoadAsync(context, previous.From, period.To, cancellationToken);
        var (interval, series) = report.Series(period);

        return TypedResults.Ok(new FinanceSummaryDto(
            period.From,
            period.To,
            previous.From,
            previous.To,
            report.Figures(period),
            report.Figures(previous),
            report.ExpensesByCategory(period),
            interval,
            series,
            await GetReceivablesAsync(context, today, cancellationToken),
            await GetInventoryAsync(context, cancellationToken)));
    }

    private static async Task<IResult> GetTopProducts(
        [AsParameters] FinancePeriodParams request,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken,
        [FromQuery] int count = 10)
    {
        var period = FinancePeriod.Resolve(request, StoreClock.Today);
        var report = await FinanceReport.LoadAsync(context, period.From, period.To, cancellationToken);
        return TypedResults.Ok(report.TopProducts(Math.Clamp(count, 1, MaxListSize)));
    }

    private static async Task<IResult> GetIdleProducts(
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken,
        [FromQuery] int days = 60,
        [FromQuery] int count = 20)
    {
        var since = DateTime.UtcNow.AddDays(-Math.Clamp(days, 1, MaxIdleDays));
        var products = await context.Products.AsNoTracking()
            .Where(p => p.CreatedAt < since)
            .Where(p => p.Sizes.Any() ? p.Sizes.Any(s => s.Quantity > 0) : p.Quantity > 0)
            .Where(p => !context.SaleItems.Any(i => i.ProductId == p.Id && i.Sale.CancelledAt == null && i.Sale.SoldAt >= since))
            .Select(p => new
            {
                p.Id,
                p.Name,
                p.Cost,
                Quantity = p.Sizes.Any() ? p.Sizes.Sum(s => s.Quantity ?? 0) : p.Quantity ?? 0,
                LastSoldAt = context.SaleItems.Where(i => i.ProductId == p.Id && i.Sale.CancelledAt == null).Max(i => (DateTime?)i.Sale.SoldAt)
            })
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(products
            .Select(p => new IdleProductDto(p.Id, p.Name, p.Quantity, p.Cost * p.Quantity, p.LastSoldAt))
            .OrderByDescending(p => p.StockValue ?? 0)
            .ThenByDescending(p => p.Quantity)
            .Take(Math.Clamp(count, 1, MaxListSize))
            .ToList());
    }

    private static async Task<ReceivableAgingDto> GetReceivablesAsync(IAppDbContext context, DateOnly today, CancellationToken cancellationToken)
    {
        var debts = await context.Sales.AsNoTracking()
            .Where(SaleExtensions.HasBalance)
            .Select(s => new { s.SoldAt, Balance = s.Total - s.PaidAmount })
            .ToListAsync(cancellationToken);

        decimal Between(int minDays, int maxDays) => debts
            .Where(d => today.DayNumber - StoreClock.DayOf(d.SoldAt).DayNumber is var age && age >= minDays && age <= maxDays)
            .Sum(d => d.Balance);

        return new ReceivableAgingDto(
            Between(int.MinValue, 15), Between(16, 30), Between(31, 60), Between(61, int.MaxValue), debts.Sum(d => d.Balance));
    }

    private static async Task<InventoryValueDto> GetInventoryAsync(IAppDbContext context, CancellationToken cancellationToken)
    {
        var stock = await context.Products.AsNoTracking()
            .Select(p => new { p.Cost, Quantity = p.Sizes.Any() ? p.Sizes.Sum(s => s.Quantity ?? 0) : p.Quantity ?? 0 })
            .ToListAsync(cancellationToken);

        return new InventoryValueDto(
            stock.Sum(p => p.Quantity),
            stock.Sum(p => p.Quantity * (p.Cost ?? 0)),
            await context.Products.CountAsync(ProductFilters.Uncounted, cancellationToken),
            stock.Count(p => p.Cost is null));
    }
}
