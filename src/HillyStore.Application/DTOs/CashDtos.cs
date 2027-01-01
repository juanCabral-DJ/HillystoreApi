using HillyStore.Domain.Enums;

namespace HillyStore.Application.DTOs;

/// <param name="Type">Entrada: se añade efectivo. Salida: se retira o se paga mercancía con él.</param>
public record CreateCashMovementRequest(CashMovementType Type, decimal Amount, string Reason, Guid? RequestId);

public record CashMovementDto(int Id, CashMovementType Type, decimal Amount, string Reason, DateTime CreatedAt);

/// <param name="CountedAmount">Efectivo contado en la caja.</param>
/// <param name="OpeningAmount">Solo en el primer cierre: efectivo con que empezó el día.</param>
/// <param name="TakenAmount">Lo que se retira al cerrar; el resto queda para el próximo día.</param>
public record CloseCashRequest(decimal? CountedAmount, decimal? OpeningAmount, decimal TakenAmount, string? Notes, Guid? RequestId);

public record VoidCashClosingRequest(string Reason);

/// <summary>Caja desde el último cierre.</summary>
/// <param name="IsFirst">True si nunca se ha cerrado: hay que indicar con cuánto se empezó.</param>
/// <param name="Expected">Opening + Payments + Deposits − Refunds − Expenses − Withdrawals.</param>
public record CashStatusDto(
    DateTime Since,
    bool IsFirst,
    decimal Opening,
    decimal Payments,
    decimal Refunds,
    decimal Expenses,
    decimal Deposits,
    decimal Withdrawals,
    decimal Expected,
    IReadOnlyList<CashMovementDto> Movements
);

/// <param name="Difference">Counted − Expected: negativo si falta dinero.</param>
/// <param name="Left">Con lo que empieza el período siguiente.</param>
public record CashClosingDto(
    int Id,
    DateTime OpenedAt,
    DateTime ClosedAt,
    decimal Opening,
    decimal Payments,
    decimal Refunds,
    decimal Expenses,
    decimal Deposits,
    decimal Withdrawals,
    decimal Expected,
    decimal Counted,
    decimal Difference,
    decimal Taken,
    decimal Left,
    string? Notes,
    DateTime? VoidedAt,
    string? VoidReason
);
