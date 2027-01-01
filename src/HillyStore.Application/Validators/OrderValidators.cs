using FluentValidation;
using HillyStore.Application.Common;
using HillyStore.Application.Common.Text;
using HillyStore.Application.DTOs;
using HillyStore.Application.Sales;
using HillyStore.Domain.Enums;

namespace HillyStore.Application.Validators;

/// <summary>Formulario público: todo texto se limita y se revisa.</summary>
public class CreateWebOrderRequestValidator : AbstractValidator<CreateWebOrderRequest>
{
    private const int MaxItems = 20;

    public CreateWebOrderRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Escribe tu nombre.")
            .MaximumLength(120).WithMessage("El nombre no puede superar 120 caracteres.")
            .PlainText();
        RuleFor(x => x.Phone)
            .Must(p => PhoneNumber.Normalize(p) is not null).WithMessage("Escribe un teléfono válido, con código de área.");
        RuleFor(x => x.Notes).MaximumLength(500).WithMessage("Las notas no pueden superar 500 caracteres.").PlainText();
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Agrega al menos una prenda.")
            .Must(items => items is null || items.Count <= MaxItems).WithMessage($"Un pedido admite hasta {MaxItems} prendas distintas.");
        RuleForEach(x => x.Items)
            .NotNull().WithMessage("La prenda no puede ser nula.")
            .SetValidator(new WebOrderItemInputValidator());
    }
}

public class WebOrderItemInputValidator : AbstractValidator<WebOrderItemInput>
{
    private const int MaxQuantity = 20;

    public WebOrderItemInputValidator()
    {
        RuleFor(x => x.Kind).IsInEnum().WithMessage("El tipo debe ser 'Inventario' o 'Shein'.");
        RuleFor(x => x.Quantity).InclusiveBetween(1, MaxQuantity).WithMessage($"La cantidad debe estar entre 1 y {MaxQuantity}.");
        RuleFor(x => x.Size).MaximumLength(30).WithMessage("La talla no puede superar 30 caracteres.").PlainText();
        RuleFor(x => x.Notes).MaximumLength(250).WithMessage("La nota no puede superar 250 caracteres.").PlainText();
        RuleFor(x => x.Link).ValidLink();
        RuleFor(x => x.ProductId).NotNull().When(x => x.Kind == SaleItemKind.Inventario).WithMessage("Elige la prenda.");
        When(x => x.Kind == SaleItemKind.Shein, () =>
        {
            RuleFor(x => x.Link).NotEmpty().WithMessage("Pega el enlace de la prenda.");
            RuleFor(x => x.ProductId).Null().WithMessage("Un encargo de Shein no lleva una prenda del catálogo.");
        });
    }
}

public class RejectWebOrderRequestValidator : AbstractValidator<RejectWebOrderRequest>
{
    public RejectWebOrderRequestValidator() => RuleFor(x => x.Reason).ValidReason();
}

public class PurchaseSheinOrdersRequestValidator : AbstractValidator<PurchaseSheinOrdersRequest>
{
    public PurchaseSheinOrdersRequestValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Elige al menos un encargo.")
            .Must(items => items is null || items.Count <= OrderRules.MaxBatch).WithMessage($"Una compra admite hasta {OrderRules.MaxBatch} encargos.")
            .Must(items => items is null || items.Where(i => i is not null).GroupBy(i => i.SaleItemId).All(g => g.Count() == 1)).WithMessage("No repitas el mismo encargo.");
        RuleForEach(x => x.Items).NotNull().WithMessage("El encargo no puede ser nulo.").ChildRules(item =>
            item.RuleFor(x => x.UnitCost).NotNull().WithMessage("Indica el costo.").ValidCost());
        RuleFor(x => x.ExtraCost).ValidCost();
        RuleFor(x => x.SupplierOrderNumber).MaximumLength(60).WithMessage("El número de pedido no puede superar 60 caracteres.");
        RuleFor(x => x.TrackingNumber).MaximumLength(60).WithMessage("El número de rastreo no puede superar 60 caracteres.");
        RuleFor(x => x.PurchasedOn).NotInTheFuture();
    }
}

public class ChangeSheinStatusRequestValidator : AbstractValidator<ChangeSheinStatusRequest>
{
    public ChangeSheinStatusRequestValidator()
    {
        RuleFor(x => x.SaleItemIds)
            .NotEmpty().WithMessage("Elige al menos un encargo.")
            .Must(ids => ids is null || ids.Count <= OrderRules.MaxBatch).WithMessage($"Puedes cambiar hasta {OrderRules.MaxBatch} encargos a la vez.");
        RuleFor(x => x.Status)
            .IsInEnum().WithMessage("El estado no es válido.")
            .NotEqual(SheinStatus.Cancelado).WithMessage("Para cancelar un encargo, anula la venta o registra la devolución.");
        RuleFor(x => x.TrackingNumber).MaximumLength(60).WithMessage("El número de rastreo no puede superar 60 caracteres.");
        RuleFor(x => x.On).NotInTheFuture();
    }
}

public class MoveSheinPurchaseRequestValidator : AbstractValidator<MoveSheinPurchaseRequest>
{
    public MoveSheinPurchaseRequestValidator()
    {
        RuleFor(x => x.Status)
            .Must(s => s is SheinStatus.EnCamino or SheinStatus.Llego).WithMessage("Una compra completa solo puede pasar a 'EnCamino' o 'Llego'. La entrega se marca por cliente.");
        RuleFor(x => x.TrackingNumber).MaximumLength(60).WithMessage("El número de rastreo no puede superar 60 caracteres.");
        RuleFor(x => x.On).NotInTheFuture();
    }
}

public class CreateCashMovementRequestValidator : AbstractValidator<CreateCashMovementRequest>
{
    public CreateCashMovementRequestValidator()
    {
        RuleFor(x => x.Type).IsInEnum().WithMessage("El tipo debe ser 'Entrada' o 'Salida'.");
        RuleFor(x => x.Amount).ValidExpenseAmount();
        RuleFor(x => x.Reason).ValidReason();
    }
}

public class CloseCashRequestValidator : AbstractValidator<CloseCashRequest>
{
    public CloseCashRequestValidator()
    {
        RuleFor(x => x.CountedAmount).NotNull().WithMessage("Indica cuánto efectivo contaste.").ValidCash();
        RuleFor(x => x.OpeningAmount).ValidCash();
        RuleFor(x => x.TakenAmount)
            .GreaterThanOrEqualTo(0).WithMessage("El retiro no puede ser negativo.")
            .Must((x, taken) => !(taken > x.CountedAmount)).WithMessage("No puedes retirar más de lo contado.")
            .TwoDecimals();
        RuleFor(x => x.Notes).MaximumLength(500).WithMessage("Las notas no pueden superar 500 caracteres.");
    }
}

public class VoidCashClosingRequestValidator : AbstractValidator<VoidCashClosingRequest>
{
    public VoidCashClosingRequestValidator() => RuleFor(x => x.Reason).ValidReason();
}

internal static class OrderRules
{
    public const int MaxBatch = 200;
    private const int MaxLinkLength = 1000;

    /// <summary>Solo http(s): el panel lo muestra como enlace y un "javascript:" se ejecutaría al tocarlo.</summary>
    public static void ValidLink<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(link => string.IsNullOrWhiteSpace(link)
                || (link.Length <= MaxLinkLength && Uri.TryCreate(link.Trim(), UriKind.Absolute, out var uri)
                    && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)))
            .WithMessage("El enlace debe empezar por https:// y no superar 1,000 caracteres.")
            .PlainText();

    /// <summary>Sin caracteres de control: PostgreSQL rechaza el nulo y los demás solo sirven para engañar.</summary>
    public static IRuleBuilderOptions<T, string?> PlainText<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(text => text is null || text.All(c => !char.IsControl(c) || c is '\n' or '\r' or '\t')).WithMessage("El texto contiene caracteres no permitidos.");

    public static void ValidCash<T>(this IRuleBuilder<T, decimal?> rule) =>
        rule.InclusiveBetween(0, Money.MaxUnitPrice).WithMessage("El monto debe estar entre 0 y 99,999,999.99.").TwoDecimals();

    public static void NotInTheFuture<T>(this IRuleBuilder<T, DateOnly?> rule) =>
        rule.Must(d => d is null || (d >= FinanceRules.Earliest && d <= StoreClock.Today)).WithMessage("La fecha no puede ser futura ni anterior a 2020.");
}
