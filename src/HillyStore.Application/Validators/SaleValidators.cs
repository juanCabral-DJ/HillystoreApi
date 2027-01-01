using FluentValidation;
using HillyStore.Application.Common.Text;
using HillyStore.Application.DTOs;
using HillyStore.Application.Sales;
using HillyStore.Domain.Enums;

namespace HillyStore.Application.Validators;

public class UpsertCustomerRequestValidator : AbstractValidator<UpsertCustomerRequest>
{
    public UpsertCustomerRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre del cliente es obligatorio.")
            .MaximumLength(120).WithMessage("El nombre no puede superar 120 caracteres.");
        RuleFor(x => x.Phone)
            .Must(p => string.IsNullOrWhiteSpace(p) || PhoneNumber.Normalize(p) is not null)
            .WithMessage("El teléfono debe tener entre 10 y 15 dígitos.");
    }
}

public class AddPaymentRequestValidator : AbstractValidator<AddPaymentRequest>
{
    public AddPaymentRequestValidator()
    {
        RuleFor(x => x.Amount)
            .GreaterThan(0).WithMessage("El abono debe ser mayor a 0.")
            .TwoDecimals();
        RuleFor(x => x.Method).IsInEnum().WithMessage("El método de pago debe ser 'Efectivo' o 'Transferencia'.");
        RuleFor(x => x.PaidAt).NotInTheFuture();
    }
}

public class SaleItemInputValidator : AbstractValidator<SaleItemInput>
{
    private const int MaxQuantity = 1_000;

    public SaleItemInputValidator()
    {
        RuleFor(x => x.Kind).IsInEnum().WithMessage("El tipo debe ser 'Inventario' o 'Shein'.");
        RuleFor(x => x.Quantity).InclusiveBetween(1, MaxQuantity).WithMessage("La cantidad debe estar entre 1 y 1,000.");

        When(x => x.Kind == SaleItemKind.Inventario, () =>
        {
            RuleFor(x => x.ProductId).NotNull().WithMessage("Elige la prenda.");
            RuleFor(x => x.UnitPrice).Null().WithMessage("El precio de una prenda del catálogo lo pone el sistema. Para rebajarla usa un descuento.");
        });

        When(x => x.Kind == SaleItemKind.Shein, () =>
        {
            RuleFor(x => x.ProductId).Null().WithMessage("Un encargo de Shein no lleva una prenda del catálogo.");
            RuleFor(x => x.Description)
                .NotEmpty().WithMessage("Describe el encargo de Shein.")
                .MaximumLength(250).WithMessage("La descripción no puede superar 250 caracteres.");
            RuleFor(x => x.Size).MaximumLength(30).WithMessage("La talla no puede superar 30 caracteres.");
            RuleFor(x => x.UnitPrice)
                .NotNull().WithMessage("Indica el precio del encargo.")
                .GreaterThan(0).WithMessage("El precio debe ser mayor a 0.")
                .LessThanOrEqualTo(Money.MaxUnitPrice).WithMessage("El precio no puede superar 99,999,999.99.")
                .TwoDecimals();
            RuleFor(x => x.UnitCost).ValidCost();
        });

        RuleFor(x => x.Link).ValidLink();
        RuleFor(x => x.Link).Must((x, link) => link is null || x.Kind == SaleItemKind.Shein).WithMessage("El enlace solo se usa en encargos de Shein.");

        this.AddDiscountRules(x => x.DiscountPercentage, x => x.DiscountAmount);
    }
}

public class CreateSaleRequestValidator : AbstractValidator<CreateSaleRequest>
{
    private const int MaxItems = 100;

    public CreateSaleRequestValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Agrega al menos una prenda.")
            .Must(items => items is null || items.Count <= MaxItems).WithMessage($"Una venta admite hasta {MaxItems} líneas.");
        RuleForEach(x => x.Items)
            .NotNull().WithMessage("La línea no puede ser nula.")
            .SetValidator(new SaleItemInputValidator());

        RuleFor(x => x.Customer)
            .Null().When(x => x.CustomerId is not null).WithMessage("Elige un cliente registrado o crea uno nuevo, no ambos.")
            .SetValidator(new UpsertCustomerRequestValidator()!);
        RuleFor(x => x.RedeemReward)
            .Must((sale, redeem) => !redeem || (sale.DiscountPercentage is null && sale.DiscountAmount is null))
            .WithMessage("La recompensa de fidelidad no se combina con otro descuento sobre el total.");

        RuleFor(x => x.Payment).SetValidator(new AddPaymentRequestValidator()!);
        RuleFor(x => x.SoldAt).NotInTheFuture();
        RuleFor(x => x.Notes).MaximumLength(500).WithMessage("Las notas no pueden superar 500 caracteres.");

        this.AddDiscountRules(x => x.DiscountPercentage, x => x.DiscountAmount);
    }
}

public class CancelSaleRequestValidator : AbstractValidator<CancelSaleRequest>
{
    public CancelSaleRequestValidator()
    {
        RuleFor(x => x.Reason).ValidReason();
        RuleFor(x => x.SheinItems)
            .Must(items => items is null || items.All(i => i is not null && Enum.IsDefined(i.Outcome))).WithMessage("El destino del encargo no es válido.")
            .Must(items => items is null || items.Where(i => i is not null).GroupBy(i => i.SaleItemId).All(g => g.Count() == 1)).WithMessage("No repitas el mismo encargo.");
        RuleFor(x => x.RefundMethod).IsInEnum().WithMessage("El método debe ser 'Efectivo' o 'Transferencia'.");
    }
}

public class VoidPaymentRequestValidator : AbstractValidator<VoidPaymentRequest>
{
    public VoidPaymentRequestValidator() => RuleFor(x => x.Reason).ValidReason();
}

public class LoyaltySettingsValidator : AbstractValidator<LoyaltySettingsDto>
{
    public LoyaltySettingsValidator()
    {
        RuleFor(x => x.StampsRequired).InclusiveBetween(1, 100).WithMessage("La tarjeta debe tener entre 1 y 100 sellos.");
        RuleFor(x => x.RewardPercentage).InclusiveBetween(1, 100).WithMessage("La recompensa debe estar entre 1% y 100%.");
        RuleFor(x => x.MinPurchase)
            .InclusiveBetween(0, Money.MaxUnitPrice).WithMessage("La compra mínima debe estar entre 0 y 99,999,999.99.")
            .TwoDecimals();
    }
}

internal static class SaleRules
{
    private static readonly TimeSpan ClockTolerance = TimeSpan.FromMinutes(5);
    private static readonly DateTimeOffset Earliest = new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static void NotInTheFuture<T>(this IRuleBuilder<T, DateTimeOffset?> rule) =>
        rule.Must(d => d is null || (d >= Earliest && d <= DateTimeOffset.UtcNow + ClockTolerance))
            .WithMessage("La fecha no puede ser futura ni anterior a 2020.");

    public static void ValidReason<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithMessage("Indica el motivo.")
            .MaximumLength(250).WithMessage("El motivo no puede superar 250 caracteres.");

    public static void AddDiscountRules<T>(this AbstractValidator<T> validator,
        System.Linq.Expressions.Expression<Func<T, decimal?>> percentage,
        System.Linq.Expressions.Expression<Func<T, decimal?>> amount)
    {
        var getPercentage = percentage.Compile();
        validator.RuleFor(percentage)
            .InclusiveBetween(0, 100).WithMessage("El descuento debe estar entre 0% y 100%.")
            .TwoDecimals();
        validator.RuleFor(amount)
            .GreaterThanOrEqualTo(0).WithMessage("El descuento no puede ser negativo.")
            .TwoDecimals()
            .Must((x, value) => value is null || getPercentage(x) is null).WithMessage("Usa un descuento en porcentaje o en monto, no ambos.");
    }
}
