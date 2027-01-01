using HillyStore.Application.Common;
using HillyStore.Application.Common.Exceptions;
using HillyStore.Application.DTOs;

namespace HillyStore.Application.Finance;

public readonly record struct FinancePeriod(DateOnly From, DateOnly To)
{
    private const int MaxDays = 366;
    private static readonly DateOnly Earliest = new(2020, 1, 1);

    public DateTime StartUtc => StoreClock.StartOfDayUtc(From);
    public DateTime EndUtc => StoreClock.StartOfDayUtc(To.AddDays(1));
    public int Days => To.DayNumber - From.DayNumber + 1;

    public bool Contains(DateOnly day) => day >= From && day <= To;

    public static FinancePeriod Resolve(FinancePeriodParams request, DateOnly today)
    {
        var to = request.To ?? today;
        var from = request.From ?? new DateOnly(to.Year, to.Month, 1);
        if (from > to)
        {
            throw new ValidationException("from", "La fecha inicial no puede ser posterior a la final.");
        }

        if (from < Earliest || to > today.AddYears(1))
        {
            throw new ValidationException("from", "El período está fuera del rango permitido.");
        }

        var period = new FinancePeriod(from, to);
        return period.Days <= MaxDays
            ? period
            : throw new ValidationException("to", $"El período no puede superar {MaxDays} días.");
    }

    /// <summary>Desde el día 1 se compara con el mes anterior hasta el mismo día; el resto, con los días justo anteriores.</summary>
    public FinancePeriod Previous()
    {
        if (From.Day != 1 || From.Year != To.Year || From.Month != To.Month)
        {
            return new FinancePeriod(From.AddDays(-Days), From.AddDays(-1));
        }

        var previousFrom = From.AddMonths(-1);
        var lastDay = From.AddDays(-1);
        var isFullMonth = To.AddDays(1).Day == 1;
        var sameDay = previousFrom.AddDays(Days - 1);
        return new FinancePeriod(previousFrom, isFullMonth || sameDay > lastDay ? lastDay : sameDay);
    }
}
