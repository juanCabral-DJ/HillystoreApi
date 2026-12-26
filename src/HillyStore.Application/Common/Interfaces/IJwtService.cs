using System.Security.Claims;
using HillyStore.Domain.Entities;

namespace HillyStore.Application.Common.Interfaces;

public interface IJwtService
{
    (string Token, DateTime ExpiresAt) GenerateToken(AdminUser user);
    /// <summary>False si la cuenta no existe, está desactivada o cambió de contraseña después de emitir el token.</summary>
    bool IsSessionValid(ClaimsPrincipal session, AdminUser? user);
}
