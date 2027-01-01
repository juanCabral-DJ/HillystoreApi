using HillyStore.Domain.Common;
using HillyStore.Domain.Enums;

namespace HillyStore.Domain.Entities;

/// <summary>Gasto fijo: genera un gasto cada mes.</summary>
public class RecurringExpense : BaseEntity
{
    public decimal Amount { get; set; }
    public ExpenseCategory Category { get; set; }
    public PaymentMethod Method { get; set; }
    public string? Description { get; set; }
    /// <summary>Día del mes; en meses más cortos se usa el último.</summary>
    public int DayOfMonth { get; set; }
    public DateOnly NextDueOn { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>Primera fecha de cobro igual o posterior a <paramref name="from"/>.</summary>
    public DateOnly FirstDueFrom(DateOnly from)
    {
        var due = DueIn(from.Year, from.Month);
        return due >= from ? due : DueAfter(due);
    }

    public DateOnly DueAfter(DateOnly due)
    {
        var nextMonth = new DateOnly(due.Year, due.Month, 1).AddMonths(1);
        return DueIn(nextMonth.Year, nextMonth.Month);
    }

    private DateOnly DueIn(int year, int month) => new(year, month, Math.Min(DayOfMonth, DateTime.DaysInMonth(year, month)));
}
