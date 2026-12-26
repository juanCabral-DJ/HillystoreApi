using FluentValidation;
using HillyStore.Application.DTOs;

namespace HillyStore.Application.Validators;

public class UpdateStoreSettingsRequestValidator : AbstractValidator<UpdateStoreSettingsRequest>
{
    private const int MaxUrlLength = 300;
    private const string UrlTooLong = "El enlace no puede exceder 300 caracteres.";
    private const string InvalidUrl = "El enlace debe ser una dirección https:// válida.";

    public UpdateStoreSettingsRequestValidator()
    {
        RuleFor(x => x.WhatsAppNumber)
            .NotEmpty().WithMessage("El número de WhatsApp es obligatorio.")
            .Matches(@"^[0-9+ ]{8,20}$").WithMessage("El formato del número de WhatsApp no es válido.");

        RuleFor(x => x.Address)
            .NotEmpty().WithMessage("La dirección física en Baní es obligatoria.")
            .MaximumLength(250).WithMessage("La dirección no puede exceder 250 caracteres.");

        RuleFor(x => x.InstagramUrl)
            .NotEmpty().WithMessage("El enlace de Instagram es obligatorio.")
            .MaximumLength(MaxUrlLength).WithMessage(UrlTooLong)
            .Must(BeHttpsUrlOrEmpty).WithMessage(InvalidUrl);

        RuleFor(x => x.FacebookUrl)
            .MaximumLength(MaxUrlLength).WithMessage(UrlTooLong)
            .Must(BeHttpsUrlOrEmpty).WithMessage(InvalidUrl);

        RuleFor(x => x.TikTokUrl)
            .MaximumLength(MaxUrlLength).WithMessage(UrlTooLong)
            .Must(BeHttpsUrlOrEmpty).WithMessage(InvalidUrl);

        RuleFor(x => x.OpensAt)
            .NotEmpty().WithMessage("La hora de apertura es obligatoria.")
            .Matches(@"^([01]?[0-9]|2[0-3]):[0-5][0-9]$").WithMessage("El formato de hora de apertura debe ser HH:mm.");

        RuleFor(x => x.ClosesAt)
            .NotEmpty().WithMessage("La hora de cierre es obligatoria.")
            .Matches(@"^([01]?[0-9]|2[0-3]):[0-5][0-9]$").WithMessage("El formato de hora de cierre debe ser HH:mm.");

        RuleFor(x => x.DepositPercentage)
            .InclusiveBetween(10, 100).WithMessage("El porcentaje de anticipo debe estar entre 10% y 100%.");

        RuleFor(x => x.SheinMinDays)
            .GreaterThan(0).WithMessage("El tiempo mínimo de entrega debe ser mayor a 0.");

        RuleFor(x => x.SheinMaxDays)
            .GreaterThanOrEqualTo(x => x.SheinMinDays).WithMessage("El tiempo máximo de entrega debe ser mayor o igual al mínimo.");
    }

    private static bool BeHttpsUrlOrEmpty(string? url) =>
        string.IsNullOrWhiteSpace(url)
        || (Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps);
}
