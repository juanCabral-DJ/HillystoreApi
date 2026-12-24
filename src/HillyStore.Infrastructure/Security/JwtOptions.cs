using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace HillyStore.Infrastructure.Security;

public sealed record JwtOptions(string Issuer, string Audience, int ExpiryDays, SymmetricSecurityKey SigningKey)
{
    private const int MinSecretBytes = 32; // HMAC-SHA256 requiere al menos 256 bits
    private const int DefaultExpiryDays = 7;

    public static JwtOptions FromConfiguration(IConfiguration configuration)
    {
        var secret = configuration["Jwt:Secret"];
        if (string.IsNullOrWhiteSpace(secret) || Encoding.UTF8.GetByteCount(secret) < MinSecretBytes)
        {
            throw new InvalidOperationException(
                $"Falta 'Jwt:Secret' o tiene menos de {MinSecretBytes} bytes. Configúralo con la variable de entorno Jwt__Secret o con 'dotnet user-secrets' (ver README).");
        }

        return new JwtOptions(
            configuration["Jwt:Issuer"] ?? "HillyStoreApi",
            configuration["Jwt:Audience"] ?? "HillyStoreUI",
            int.TryParse(configuration["Jwt:ExpiryDays"], out var days) && days > 0 ? days : DefaultExpiryDays,
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)));
    }
}
