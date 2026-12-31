using FluentValidation;
using HillyStore.Application.DTOs;

namespace HillyStore.Application.Validators;

public class CreateProductRequestValidator : AbstractValidator<CreateProductRequest>
{
    private const decimal MaxPrice = 99_999_999.99m; // columna numeric(10,2)

    public CreateProductRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre de la prenda es obligatorio.")
            .MaximumLength(180).WithMessage("El nombre no puede exceder 180 caracteres.");

        RuleFor(x => x.Price)
            .GreaterThan(0).WithMessage("El precio en RD$ debe ser mayor a 0.")
            .LessThanOrEqualTo(MaxPrice).WithMessage("El precio en RD$ no puede superar 99,999,999.99.");

        RuleFor(x => x.Cost).ValidCost();

        RuleFor(x => x.Slug)
            .MaximumLength(180).WithMessage("El slug no puede exceder 180 caracteres.");

        RuleFor(x => x.CategoryId)
            .GreaterThan(0).WithMessage("Debe seleccionar una categoría válida.");

        RuleFor(x => x.Audience)
            .IsInEnum().WithMessage("El público objetivo debe ser 'Mujeres' o 'Hombres'.");

        RuleFor(x => x.Sizes)
            .Must(HaveUniqueLabels).WithMessage("No puede haber tallas repetidas.");

        RuleForEach(x => x.Sizes).NotNull().WithMessage("La talla no puede ser nula.").ChildRules(size =>
        {
            size.RuleFor(s => s.Label)
                .NotEmpty().WithMessage("La etiqueta de la talla es obligatoria.")
                .MaximumLength(30).WithMessage("La talla no puede superar 30 caracteres.");
        });
    }

    // Las etiquetas se guardan sin espacios extremos y en mayúsculas: "m" y "M " son la misma talla
    private static bool HaveUniqueLabels(List<UpsertProductSizeInput>? sizes)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return sizes is null || sizes.All(s => s?.Label is null || seen.Add(s.Label.Trim()));
    }
}
