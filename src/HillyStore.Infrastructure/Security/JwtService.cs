using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Domain.Entities;
using Microsoft.IdentityModel.Tokens;

namespace HillyStore.Infrastructure.Security;

public class JwtService : IJwtService
{
    private readonly JwtOptions _options;

    public JwtService(JwtOptions options)
    {
        _options = options;
    }

    public (string Token, DateTime ExpiresAt) GenerateToken(AdminUser user)
    {
        var credentials = new SigningCredentials(_options.SigningKey, SecurityAlgorithms.HmacSha256);

        var expiresAt = DateTime.UtcNow.AddDays(_options.ExpiryDays);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim("displayName", user.DisplayName),
            new Claim(ClaimTypes.Role, "Admin"),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = expiresAt,
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            SigningCredentials = credentials
        };

        var tokenHandler = new JwtSecurityTokenHandler();
        var token = tokenHandler.CreateToken(tokenDescriptor);

        return (tokenHandler.WriteToken(token), expiresAt);
    }
}
