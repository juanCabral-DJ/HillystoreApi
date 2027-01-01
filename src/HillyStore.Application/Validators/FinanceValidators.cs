using FluentValidation;
using HillyStore.Application.Common;
using HillyStore.Application.DTOs;
using HillyStore.Application.Sales;
using HillyStore.Domain.Enums;

namespace HillyStore.Application.Validators;

public class UpsertExpenseRequestValidator : AbstractValidator<UpsertExpenseRequest>
{
    public UpsertExpenseRequestValidator()
    {
        RuleFor(x => x.Amount).ValidExpenseAmount();
        RuleFor(x => x.Category).IsInEnum().WithMessage("La categoría no es válida.");
        RuleFor(x => x.Method).IsInEnum().WithMessage("El método de pago debe ser 'Efectivo' o 'Transferencia'.");
        RuleFor(x => x.Description).ValidExpenseDescription(x => x.Category);
        RuleFor(x => x.SpentOn)
            .Must(d => d is null || (d >= FinanceRules.Earliest && d <= StoreClock.Today))
            .WithMessage("La fecha no puede ser futura ni anterior a 2020.");
    }
}

public class UpsertRecurringExpenseRequestValidator : AbstractValidator<UpsertRecurringExpenseRequest>
{
    public UpsertRecurringExpenseRequestValidator()
    {
        RuleFor(x => x.Amount).ValidExpenseAmount();
        RuleFor(x => x.Category).IsInEnum().WithMessage("La categoría no es válida.");
        RuleFor(x => x.Method).IsInEnum().WithMessage("El método de pago debe ser 'Efectivo' o 'Transferencia'.");
        RuleFor(x => x.Description).ValidExpenseDescription(x => x.Category);
        RuleFor(x => x.DayOfMonth).InclusiveBetween(1, 31).WithMessage("El día debe estar entre 1 y 31.");
        RuleFor(x => x.StartsOn)
            .Must(d => d is null || (d >= FinanceRules.Earliest && d <= StoreClock.Today.AddYears(1)))
            .WithMessage("La fecha de inicio debe estar entre 2020 y un año desde hoy.");
    }
}

public class VoidExpenseRequestValidator : AbstractValidator<VoidExpenseRequest>
{
    public VoidExpenseRequestValidator() => RuleFor(x => x.Reason).ValidReason();
}

public class CreateSaleReturnRequestValidator : AbstractValidator<CreateSaleReturnRequest>
{
    public CreateSaleReturnRequestValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Indica qué prendas se devuelven.")
            .Must(items => items is null || items.All(i => i is { Quantity: > 0 })).WithMessage("Cada cantidad debe ser mayor a 0.")
            .Must(items => items is null || items.All(i => i?.Shein is null || Enum.IsDefined(i.Shein.Outcome))).WithMessage("El destino del encargo no es válido.")
            .Must(items => items is null || items.Where(i => i is not null).GroupBy(i => (i.SaleItemId, i.IsDamaged)).All(g => g.Count() == 1))
            .WithMessage("No repitas la misma prenda.");
        RuleFor(x => x.Reason).ValidReason();
        RuleFor(x => x.RefundMethod).IsInEnum().WithMessage("El método debe ser 'Efectivo' o 'Transferencia'.");
    }
}

public class SetSaleItemCostRequestValidator : AbstractValidator<SetSaleItemCostRequest>
{
    public SetSaleItemCostRequestValidator() =>
        RuleFor(x => x.UnitCost).NotNull().WithMessage("Indica el costo.").ValidCost();
}

internal static class FinanceRules
{
    public static readonly DateOnly Earliest = new(2020, 1, 1);

    public static void ValidExpenseAmount<T>(this IRuleBuilder<T, decimal> rule) =>
        rule.GreaterThan(0).WithMessage("El monto debe ser mayor a 0.")
            .LessThanOrEqualTo(Money.MaxUnitPrice).WithMessage("El monto no puede superar 99,999,999.99.")
            .TwoDecimals();

    public static void ValidExpenseDescription<T>(this IRuleBuilder<T, string?> rule, Func<T, ExpenseCategory> category) =>
        rule.MaximumLength(250).WithMessage("La descripción no puede superar 250 caracteres.")
            .Must((x, text) => category(x) != ExpenseCategory.Otro || !string.IsNullOrWhiteSpace(text)).WithMessage("Describe el gasto.");
}
