using HillyStore.Application.Common.Models;
using HillyStore.Domain.Enums;

namespace HillyStore.Application.DTOs;

/// <param name="SpentOn">Día del gasto; hoy si se omite.</param>
/// <param name="Description">Obligatoria si la categoría es Otro.</param>
/// <param name="RequestId">Opcional: repetir la petición con el mismo valor no crea otro gasto.</param>
public record UpsertExpenseRequest(
    decimal Amount,
    ExpenseCategory Category,
    PaymentMethod Method,
    DateOnly? SpentOn,
    string? Description,
    Guid? RequestId
);

public record VoidExpenseRequest(string Reason);

public record ExpenseDto(
    int Id,
    DateOnly SpentOn,
    decimal Amount,
    ExpenseCategory Category,
    PaymentMethod Method,
    string? Description,
    int? RecurringExpenseId,
    DateTime? VoidedAt,
    string? VoidReason
);

public record ExpenseFilterParams(
    DateOnly? From = null,
    DateOnly? To = null,
    ExpenseCategory? Category = null,
    int Page = 1,
    int PageSize = 20
);

/// <param name="TotalAmount">Suma de todos los gastos filtrados, sin los anulados.</param>
public record ExpensesDto(decimal TotalAmount, PaginatedResponse<ExpenseDto> Expenses);

/// <param name="StartsOn">Desde cuándo se cobra; hoy si se omite. Los cambios no afectan a los gastos ya generados.</param>
public record UpsertRecurringExpenseRequest(
    decimal Amount,
    ExpenseCategory Category,
    PaymentMethod Method,
    string? Description,
    int DayOfMonth,
    DateOnly? StartsOn,
    bool IsActive = true
);

public record RecurringExpenseDto(
    int Id,
    decimal Amount,
    ExpenseCategory Category,
    PaymentMethod Method,
    string? Description,
    int DayOfMonth,
    DateOnly NextDueOn,
    bool IsActive
);
