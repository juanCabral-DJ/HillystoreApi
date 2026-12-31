using System.Data.Common;
using System.Net;
using System.Text.Json;
using HillyStore.Application.Common.Exceptions;
using HillyStore.Application.Common.Models;
using Microsoft.EntityFrameworkCore;

namespace HillyStore.Api.Middlewares;

public class GlobalExceptionHandlerMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionHandlerMiddleware> _logger;
    private readonly IHostEnvironment _env;

    public GlobalExceptionHandlerMiddleware(RequestDelegate next, ILogger<GlobalExceptionHandlerMiddleware> logger, IHostEnvironment env)
    {
        _next = next;
        _logger = logger;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        context.Response.ContentType = "application/json";

        var (statusCode, code, message, errors) = exception switch
        {
            ValidationException validationEx => (
                HttpStatusCode.BadRequest,
                "VALIDATION_FAILED",
                validationEx.Message,
                validationEx.Errors
            ),
            NotFoundException notFoundEx => (
                HttpStatusCode.NotFound,
                "NOT_FOUND",
                notFoundEx.Message,
                (IDictionary<string, string[]>?)null
            ),
            UnauthorizedAccessException => (
                HttpStatusCode.Unauthorized,
                "UNAUTHORIZED",
                "No tienes autorización para acceder a este recurso.",
                null
            ),
            BadHttpRequestException badRequestEx => (
                (HttpStatusCode)badRequestEx.StatusCode,
                "BAD_REQUEST",
                "La solicitud no es válida. Revisa el formato y los valores enviados.",
                null
            ),
            // Otra petición cambió las mismas existencias, abonos o sellos
            DbUpdateConcurrencyException => (
                HttpStatusCode.Conflict,
                "CONFLICT",
                "Los datos cambiaron mientras guardabas. Actualiza la página e inténtalo de nuevo.",
                null
            ),
            // 23505: valor único repetido · 23503: referencia inexistente o en uso
            DbUpdateException { InnerException: DbException { SqlState: "23505" or "23503" } } => (
                HttpStatusCode.Conflict,
                "CONFLICT",
                "Los datos entran en conflicto con otro registro. Actualiza la página e inténtalo de nuevo.",
                null
            ),
            _ => (
                HttpStatusCode.InternalServerError,
                "INTERNAL_ERROR",
                _env.IsDevelopment() ? exception.Message : "Ocurrió un error interno en el servidor. Por favor intenta más tarde.",
                null
            )
        };

        if (statusCode >= HttpStatusCode.InternalServerError)
        {
            _logger.LogError(exception, "Error no controlado procesando la solicitud: {Path}", context.Request.Path);
        }
        else
        {
            _logger.LogInformation("Solicitud rechazada ({StatusCode} {Code}): {Path}. {Reason}", (int)statusCode, code, context.Request.Path, exception.Message);
        }

        context.Response.StatusCode = (int)statusCode;

        var apiError = new ApiError((int)statusCode, code, message, errors);
        var json = JsonSerializer.Serialize(apiError, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });

        await context.Response.WriteAsync(json);
    }
}
