namespace HillyStore.Application.Common.Text;

public static class PhoneNumber
{
    private const int LocalLength = 10;
    private const int MaxLength = 15; // E.164

    /// <summary>"+1 (829) 555-1234" → "8295551234". Devuelve null si está vacío o no puede ser un teléfono.</summary>
    public static string? Normalize(string? phone)
    {
        var digits = string.Concat((phone ?? string.Empty).Where(char.IsAsciiDigit));
        if (digits.Length == LocalLength + 1 && digits[0] == '1')
        {
            digits = digits[1..];
        }

        return digits.Length is >= LocalLength and <= MaxLength ? digits : null;
    }
}
