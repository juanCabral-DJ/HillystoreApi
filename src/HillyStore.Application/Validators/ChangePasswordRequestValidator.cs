using System.Text;
using FluentValidation;
using HillyStore.Application.DTOs;

namespace HillyStore.Application.Validators;

public class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public const int MinPasswordLength = 12;
    private const int MaxPasswordBytes = 72; // BCrypt ignora todo lo que exceda 72 bytes

    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword)
            .NotEmpty().WithMessage("La contraseña actual es obligatoria.");

        RuleFor(x => x.NewPassword)
            .NotEmpty().WithMessage("La contraseña nueva es obligatoria.")
            .MinimumLength(MinPasswordLength).WithMessage($"La contraseña nueva debe tener al menos {MinPasswordLength} caracteres.")
            .Must(p => p is null || Encoding.UTF8.GetByteCount(p) <= MaxPasswordBytes).WithMessage($"La contraseña nueva no puede superar {MaxPasswordBytes} bytes.")
            .NotEqual(x => x.CurrentPassword).WithMessage("La contraseña nueva debe ser distinta de la actual.");
    }
}
