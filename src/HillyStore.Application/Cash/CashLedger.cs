using HillyStore.Application.Common;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.DTOs;
using HillyStore.Domain.Entities;
using HillyStore.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HillyStore.Application.Cash;

/// <summary>Calcula el efectivo que debe haber en la caja desde el último cierre.</summary>
public static class CashLedger
{
    public static Task<CashClosing?> LastClosingAsync(IAppDbContext context, CancellationToken cancellationToken) =>
        context.CashClosings.Where(c => c.VoidedAt == null).OrderByDescending(c => c.ClosedAt).FirstOrDefaultAsync(cancellationToken);

    /// <param name="opening">Solo se usa si nunca se ha cerrado la caja.</param>
    public static async Task<CashStatusDto> StatusAsync(IAppDbContext context, CashClosing? last, DateTime until, decimal opening, CancellationToken cancellationToken)
    {
        var since = last?.ClosedAt ?? StoreClock.StartOfDayUtc(StoreClock.DayOf(until));
        var sinceDay = StoreClock.DayOf(since);

        var payments = await context.SalePayments
            .Where(p => p.VoidedAt == null && p.Method == PaymentMethod.Efectivo && p.PaidAt > since && p.PaidAt <= until)
            .SumAsync(p => p.Amount, cancellationToken);
        var refunds = await context.SaleRefunds
            .Where(r => r.Method == PaymentMethod.Efectivo && r.RefundedAt > since && r.RefundedAt <= until)
            .SumAsync(r => r.Amount, cancellationToken);
        var registered = await context.Expenses.AsNoTracking()
            .Where(e => e.VoidedAt == null && e.Method == PaymentMethod.Efectivo && e.CreatedAt > since && e.CreatedAt <= until)
            .Select(e => new { e.SpentOn, e.CreatedAt, e.Amount })
            .ToListAsync(cancellationToken);
        // Un gasto anotado tarde, de un día ya cerrado, faltaba en aquel conteo: no se resta otra vez
        var expenses = registered.Where(e => e.SpentOn > sinceDay || e.SpentOn == StoreClock.DayOf(e.CreatedAt)).Sum(e => e.Amount);
        var movements = await context.CashMovements.AsNoTracking()
            .Where(m => m.VoidedAt == null && m.CreatedAt > since && m.CreatedAt <= until)
            .OrderByDescending(m => m.Id)
            .ToListAsync(cancellationToken);

        decimal Moved(CashMovementType type) => movements.Where(m => m.Type == type).Sum(m => m.Amount);
        var (deposits, withdrawals) = (Moved(CashMovementType.Entrada), Moved(CashMovementType.Salida));
        var start = last?.LeftAmount ?? opening;

        return new CashStatusDto(since, last is null, start, payments, refunds, expenses, deposits, withdrawals,
            start + payments + deposits - refunds - expenses - withdrawals,
            movements.Select(ToDto).ToList());
    }

    public static CashMovementDto ToDto(CashMovement m) => new(m.Id, m.Type, m.Amount, m.Reason, m.CreatedAt);
}
