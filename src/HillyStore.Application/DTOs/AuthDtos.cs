namespace HillyStore.Application.DTOs;

public record AuthLoginRequest(string Email, string Password);

public record AdminUserDto(int Id, string Email, string DisplayName);

public record AuthLoginResponse(string Token, DateTime ExpiresAt, AdminUserDto User);
