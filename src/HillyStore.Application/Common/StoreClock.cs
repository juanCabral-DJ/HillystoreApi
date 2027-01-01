namespace HillyStore.Application.Common;

/// <summary>Fechas de la tienda. República Dominicana usa UTC-4 todo el año, sin horario de verano.</summary>
public static class StoreClock
{
    private static readonly TimeSpan Offset = TimeSpan.FromHours(-4);

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow + Offset);

    public static DateOnly DayOf(DateTime utc) => DateOnly.FromDateTime(utc + Offset);

    /// <summary>Instante UTC en que empieza ese día en la tienda.</summary>
    public static DateTime StartOfDayUtc(DateOnly day) =>
        new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), Offset).UtcDateTime;
}
