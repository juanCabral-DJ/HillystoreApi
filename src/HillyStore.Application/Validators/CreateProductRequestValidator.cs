using FluentValidation;
using HillyStore.Application.DTOs;

namespace HillyStore.Application.Validators;

public class CreateProductRequestValidator : AbstractValidator<CreateProductRequest>
{
    public CreateProductRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre de la prenda es obligatorio.")
            .MaximumLength(180).WithMessage("El nombre no puede exceder 180 caracteres.");

        RuleFor(x => x.Price)
            .GreaterThan(0).WithMessage("El precio en RD$ debe ser mayor a 0.");

        RuleFor(x => x.CategoryId)
            .GreaterThan(0).WithMessage("Debe seleccionar una categoría válida.");

        RuleFor(x => x.Audience)
            .IsInEnum().WithMessage("El público objetivo debe ser 'Mujeres' o 'Hombres'.");

        RuleForEach(x => x.Sizes).ChildRules(size =>
        {
            size.RuleFor(s => s.Label)
                .NotEmpty().WithMessage("La etiqueta de la talla es obligatoria.")
                .MaximumLength(30).WithMessage("La talla no puede superar 30 caracteres.");
        });
    }
}
