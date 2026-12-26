using System.Security.Claims;
using FluentValidation;
using HillyStore.Application.Common.Exceptions;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.Common.Models;
using HillyStore.Application.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ValidationException = HillyStore.Application.Common.Exceptions.ValidationException;

namespace HillyStore.Api.Endpoints.Auth;

public static class AuthEndpoints
{
    public const string RateLimitPolicy = "auth";

    public static RouteGroupBuilder MapAuthEndpoints(this RouteGroupBuilder group)
    {
        group.RequireRateLimiting(RateLimitPolicy);

        group.MapPost("/login", Login)
            .WithName("AuthLogin")
            .WithSummary("Inicio de sesión administrativo y obtención de token JWT")
            .Produces<AuthLoginResponse>(StatusCodes.Status200OK)
            .Produces<ApiError>(StatusCodes.Status400BadRequest)
            .Produces<ApiError>(StatusCodes.Status401Unauthorized)
            .Produces<ApiError>(StatusCodes.Status429TooManyRequests);

        group.MapPost("/change-password", ChangePassword)
            .RequireAuthorization()
            .WithName("AuthChangePassword")
            .WithSummary("Cambiar la contraseña del administrador autenticado")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApiError>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ApiError>(StatusCodes.Status429TooManyRequests);

        return group;
    }

    private static async Task<IResult> Login(
        [FromBody] AuthLoginRequest request,
        [FromServices] IValidator<AuthLoginRequest> validator,
        [FromServices] IAppDbContext context,
        [FromServices] IPasswordHasher passwordHasher,
        [FromServices] IJwtService jwtService,
        CancellationToken cancellationToken)
    {
        var validationResult = await validator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            throw new ValidationException(validationResult.Errors);
        }

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var admin = await context.AdminUsers
            .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail && u.IsActive, cancellationToken);

        if (!passwordHasher.VerifyPassword(request.Password, admin?.PasswordHash) || admin == null)
        {
            return TypedResults.Json(
                new ApiError(StatusCodes.Status401Unauthorized, "INVALID_CREDENTIALS", "Correo electrónico o contraseña incorrectos."),
                statusCode: StatusCodes.Status401Unauthorized
            );
        }

        admin.LastLoginAt = DateTime.UtcNow;
        await context.SaveChangesAsync(cancellationToken);

        var (token, expiresAt) = jwtService.GenerateToken(admin);

        var response = new AuthLoginResponse(
            token,
            expiresAt,
            new AdminUserDto(admin.Id, admin.Email, admin.DisplayName)
        );

        return TypedResults.Ok(response);
    }

    private static async Task<IResult> ChangePassword(
        [FromBody] ChangePasswordRequest request,
        ClaimsPrincipal user,
        [FromServices] IValidator<ChangePasswordRequest> validator,
        [FromServices] IAppDbContext context,
        [FromServices] IPasswordHasher passwordHasher,
        CancellationToken cancellationToken)
    {
        var validationResult = await validator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            throw new ValidationException(validationResult.Errors);
        }

        if (!int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var adminId))
        {
            return TypedResults.Unauthorized();
        }

        var admin = await context.AdminUsers
            .FirstOrDefaultAsync(u => u.Id == adminId && u.IsActive, cancellationToken);
        if (admin == null)
        {
            return TypedResults.Unauthorized();
        }

        if (!passwordHasher.VerifyPassword(request.CurrentPassword, admin.PasswordHash))
        {
            throw new ValidationException("currentPassword", "La contraseña actual es incorrecta.");
        }

        admin.PasswordHash = passwordHasher.HashPassword(request.NewPassword);
        await context.SaveChangesAsync(cancellationToken);

        return TypedResults.NoContent();
    }
}
