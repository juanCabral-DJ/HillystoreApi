using FluentValidation;
using HillyStore.Application.Catalog;
using HillyStore.Application.DTOs;
using HillyStore.Application.Sales;
using HillyStore.Domain.Enums;

namespace HillyStore.Application.Validators;

public class AddStockRequestValidator : AbstractValidator<AddStockRequest>
{
    public AddStockRequestValidator()
    {
        RuleFor(x => x.Lines).ValidStockLines(minQuantity: 1);
        RuleFor(x => x.Reason).OneOf(StockReason.Compra, StockReason.DevolucionCliente, StockReason.Encontrada, StockReason.Otro);
        RuleFor(x => x.UnitCost)
            .ValidCost()
            .Must((entry, cost) => cost is null || entry.Reason == StockReason.Compra).WithMessage("El costo solo se indica en las compras.");
        RuleFor(x => x.Note).ValidStockNote(x => x.Reason);
    }
}

public class RemoveStockRequestValidator : AbstractValidator<RemoveStockRequest>
{
    public RemoveStockRequestValidator()
    {
        RuleFor(x => x.Lines).ValidStockLines(minQuantity: 1);
        RuleFor(x => x.Reason).OneOf(StockReason.Danada, StockReason.Perdida, StockReason.UsoPropio,
            StockReason.Regalo, StockReason.DevolucionProveedor, StockReason.Otro);
        RuleFor(x => x.Note).ValidStockNote(x => x.Reason);
    }
}

public class CountStockRequestValidator : AbstractValidator<CountStockRequest>
{
    public CountStockRequestValidator()
    {
        RuleFor(x => x.Lines).ValidStockLines(minQuantity: 0);
        RuleFor(x => x.Note).MaximumLength(250).WithMessage("La nota no puede superar 250 caracteres.");
    }
}

public class SetOfferRequestValidator : AbstractValidator<SetOfferRequest>
{
    public SetOfferRequestValidator()
    {
        RuleFor(x => x.Price)
            .GreaterThan(0).WithMessage("El precio de oferta debe ser mayor a 0.")
            .TwoDecimals();
        RuleFor(x => x.EndsOn)
            .Must((offer, endsOn) => !(endsOn < offer.StartsOn)).WithMessage("La oferta no puede terminar antes de empezar.");
    }
}

public static class StoreRules
{
    public static void OneOf<T>(this IRuleBuilder<T, StockReason?> rule, params StockReason[] allowed) =>
        rule.Must(r => r is { } reason && allowed.Contains(reason)).WithMessage($"El motivo debe ser uno de estos: {string.Join(", ", allowed)}.");

    public static void ValidStockNote<T>(this IRuleBuilder<T, string?> rule, Func<T, StockReason?> reason) =>
        rule.MaximumLength(250).WithMessage("La nota no puede superar 250 caracteres.")
            .Must((x, note) => reason(x) != StockReason.Otro || !string.IsNullOrWhiteSpace(note)).WithMessage("Explica el motivo en la nota.");

    public static IRuleBuilderOptions<T, decimal> TwoDecimals<T>(this IRuleBuilder<T, decimal> rule) =>
        rule.Must(v => decimal.Round(v, 2) == v).WithMessage("El monto admite como máximo 2 decimales.");

    public static IRuleBuilderOptions<T, decimal?> TwoDecimals<T>(this IRuleBuilder<T, decimal?> rule) =>
        rule.Must(v => v is null || decimal.Round(v.Value, 2) == v).WithMessage("El monto admite como máximo 2 decimales.");

    public static IRuleBuilderOptions<T, decimal?> ValidCost<T>(this IRuleBuilder<T, decimal?> rule) =>
        rule.InclusiveBetween(0, Money.MaxUnitPrice).WithMessage("El costo debe estar entre 0 y 99,999,999.99.").TwoDecimals();

    public static IRuleBuilderOptions<T, List<StockLineInput>> ValidStockLines<T>(this IRuleBuilder<T, List<StockLineInput>> rule, int minQuantity) =>
        rule.NotEmpty().WithMessage("Indica al menos una cantidad.")
            .Must(lines => lines is null || lines.All(l => l is not null && l.Quantity >= minQuantity && l.Quantity <= StockLedger.MaxQuantity))
            .WithMessage($"Cada cantidad debe estar entre {minQuantity} y {StockLedger.MaxQuantity:N0}.")
            .Must(lines => lines is null || lines.Where(l => l is not null).GroupBy(l => StockLedger.NormalizeLabel(l.Size)).All(g => g.Count() == 1))
            .WithMessage("No puede haber tallas repetidas.");
}
