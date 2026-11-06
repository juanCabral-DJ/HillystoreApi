using FluentValidation;
using HillyStore.Application.DTOs;

namespace HillyStore.Application.Validators;

public class UpsertFaqRequestValidator : AbstractValidator<UpsertFaqRequest>
{
    public UpsertFaqRequestValidator()
    {
        RuleFor(x => x.Question)
            .NotEmpty().WithMessage("La pregunta es obligatoria.")
            .MaximumLength(250).WithMessage("La pregunta no puede superar 250 caracteres.");

        RuleFor(x => x.Answer)
            .NotEmpty().WithMessage("La respuesta es obligatoria.");
    }
}
