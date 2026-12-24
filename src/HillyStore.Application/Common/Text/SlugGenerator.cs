using System.Text;

namespace HillyStore.Application.Common.Text;

public static class SlugGenerator
{
    /// <summary>Convierte "Pantalón Baní Niña" en "pantalon-bani-nina".</summary>
    public static string Generate(string input, string fallback)
    {
        var slug = new StringBuilder(input.Length);

        // FormD separa la letra de su acento; al descartar el acento queda la letra base
        foreach (var c in input.Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                slug.Append(c);
            }
            else if ((char.IsWhiteSpace(c) || c == '-') && slug.Length > 0 && slug[^1] != '-')
            {
                slug.Append('-');
            }
        }

        var result = slug.ToString().TrimEnd('-');
        return result.Length == 0 ? fallback : result;
    }
}
