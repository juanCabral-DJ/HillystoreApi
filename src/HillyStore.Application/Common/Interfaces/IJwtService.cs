using HillyStore.Domain.Entities;

namespace HillyStore.Application.Common.Interfaces;

public interface IJwtService
{
    (string Token, DateTime ExpiresAt) GenerateToken(AdminUser user);
}
