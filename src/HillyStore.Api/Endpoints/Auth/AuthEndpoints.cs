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
    public static RouteGroupBuilder MapAuthEndpoints(this RouteGroupBuilder group)
    {
        group.MapPost("/login", Login)
            .WithName("AuthLogin")
            .WithSummary("Inicio de sesión administrativo y obtención de token JWT")
            .Produces<AuthLoginResponse>(StatusCodes.Status200OK)
            .Produces<ApiError>(StatusCodes.Status400BadRequest)
            .Produces<ApiError>(StatusCodes.Status401Unauthorized);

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

        if (admin == null || !passwordHasher.VerifyPassword(request.Password, admin.PasswordHash))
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
}
