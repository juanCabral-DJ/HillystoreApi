namespace HillyStore.Application.Common.Interfaces;

public interface IPasswordHasher
{
    string HashPassword(string password);
    /// <summary>Con hash nulo siempre devuelve false, con el mismo coste que una verificación real.</summary>
    bool VerifyPassword(string password, string? passwordHash);
}
