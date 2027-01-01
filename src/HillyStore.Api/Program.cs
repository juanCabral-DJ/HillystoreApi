using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using HillyStore.Api.Endpoints.Admin;
using HillyStore.Api.Endpoints.Auth;
using HillyStore.Api.Endpoints.Public;
using HillyStore.Api.Middlewares;
using HillyStore.Api.Workers;
using HillyStore.Application;
using HillyStore.Application.Common.Models;
using HillyStore.Infrastructure;
using HillyStore.Infrastructure.Persistence;
using HillyStore.Infrastructure.Persistence.Seeders;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// Serializar enums como texto ("Mujeres", "Hombres") en Minimal APIs y Swagger
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});
builder.Services.Configure<Microsoft.AspNetCore.Mvc.JsonOptions>(options =>
{
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// Los errores de binding pasan por GlobalExceptionHandlerMiddleware en todos los entornos
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);

// Fuera de desarrollo no se permite el fallback a base de datos en memoria
if (!builder.Environment.IsDevelopment() && string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("DefaultConnection")))
{
    throw new InvalidOperationException("Falta 'ConnectionStrings:DefaultConnection'. Configúrala con la variable de entorno ConnectionStrings__DefaultConnection.");
}

// 1. Inyección de dependencias (Clean Architecture)
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// Lista para recibir tráfico solo si la base responde y tiene el esquema al día
builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>(customTestQuery: async (db, cancellationToken) =>
        !db.Database.IsRelational() || !(await db.Database.GetPendingMigrationsAsync(cancellationToken)).Any());

// 2. Swagger / OpenAPI con soporte para Authorization Bearer JWT
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "HillyStore API",
        Version = "v1",
        Description = "API REST de HillyStore (Baní, República Dominicana) · Minimal APIs + Clean Architecture"
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Ingresa tu token JWT en formato: Bearer {tu_token}"
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// 3. Configuración de CORS para el Frontend Angular
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? new[] { "http://localhost:4200", "http://localhost:4000" };

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()
            .WithExposedHeaders("Content-Disposition"); // nombre del Excel al descargarlo
    });
});

// Redes (CIDR) de los proxies propios. Solo a ellos se les cree X-Forwarded-For: cualquier otro
// podría inventarse la IP y saltarse el límite de intentos.
var trustedNetworks = (builder.Configuration.GetSection("ForwardedHeaders:TrustedNetworks").Get<string[]>() ?? [])
    .Where(cidr => !string.IsNullOrWhiteSpace(cidr))
    .Select(cidr => Microsoft.AspNetCore.HttpOverrides.IPNetwork.TryParse(cidr.Trim(), out var network)
        ? network
        : throw new InvalidOperationException($"'ForwardedHeaders:TrustedNetworks' contiene una red no válida: '{cidr}'. Usa el formato CIDR, p. ej. 10.0.0.0/8."))
    .ToList();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
    options.ForwardLimit = null; // recorre la cadena hasta la primera IP que no sea de un proxy propio
    options.KnownProxies.Clear();
    options.KnownNetworks.Clear();
    trustedNetworks.ForEach(options.KnownNetworks.Add);
});

// Límites por IP: intentos de acceso y pedidos de la página
const int authAttemptsPerMinute = 10;
const int webOrdersPerWindow = 10;
var webOrderWindow = TimeSpan.FromMinutes(10);
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy(AuthEndpoints.RateLimitPolicy, httpContext => RateLimitPartition.GetFixedWindowLimiter(
        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = authAttemptsPerMinute, Window = TimeSpan.FromMinutes(1) }));

    options.AddPolicy(WebOrderEndpoints.RateLimitPolicy, httpContext => RateLimitPartition.GetFixedWindowLimiter(
        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = webOrdersPerWindow, Window = webOrderWindow }));

    options.OnRejected = async (context, cancellationToken) =>
    {
        var response = context.HttpContext.Response;
        response.StatusCode = StatusCodes.Status429TooManyRequests;
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
        }

        await response.WriteAsJsonAsync(
            new ApiError(StatusCodes.Status429TooManyRequests, "TOO_MANY_REQUESTS", "Demasiados intentos. Espera unos minutos e inténtalo de nuevo."),
            cancellationToken);
    };
});

builder.Services.AddHostedService<MaintenanceWorker>();

var app = builder.Build();

// 4. Sembrado de base de datos automático al iniciar
using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        var seeder = scope.ServiceProvider.GetRequiredService<DbInitializer>();
        await seeder.SeedAsync();
    }
    catch (Exception ex)
    {
        logger.LogWarning("AVISO: No se pudo conectar a la base de datos PostgreSQL con las credenciales de appsettings.json ({Message}). Asegúrate de configurar la contraseña correcta de PostgreSQL en appsettings.json.", ex.Message);
    }
}

// 5. Pipeline HTTP
if (trustedNetworks.Count > 0)
{
    app.UseForwardedHeaders(); // primero: el resto del pipeline ya ve la IP del visitante
}

app.UseMiddleware<GlobalExceptionHandlerMiddleware>();

// Swagger solo en desarrollo
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "HillyStore API v1");
        c.RoutePrefix = "swagger";
        c.DocumentTitle = "HillyStore API - Documentación Swagger";
        c.DisplayRequestDuration();
    });

    // Redirigir la raíz / hacia /swagger
    app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
}

app.UseCors("FrontendPolicy");
app.UseRateLimiter();

// Servir archivos estáticos de fotos (/uploads/products/*.webp)
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();

// live: el proceso responde · ready: además, la base de datos está operativa
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready");

// 6. Registro de Minimal APIs Públicas
var publicApi = app.MapGroup("/api");

publicApi.MapGroup("/products").WithTags("Prendas (Catálogo Público)").MapProductEndpoints();
publicApi.MapGroup("/categories").WithTags("Categorías (Público)").MapCategoryEndpoints();
publicApi.MapGroup("/settings").WithTags("Ajustes de Tienda (Público)").MapSettingsEndpoints();
publicApi.MapGroup("/faqs").WithTags("Preguntas Frecuentes (Público)").MapFaqEndpoints();
publicApi.MapGroup("/orders").WithTags("Pedidos (Público)").MapWebOrderEndpoints();
publicApi.MapGroup("/auth").WithTags("Autenticación (Login)").MapAuthEndpoints();

// 7. Registro de Minimal APIs Privadas (Panel Administrativo)
var adminApi = publicApi.MapGroup("/admin").RequireAuthorization();

adminApi.MapAdminProductEndpoints();
adminApi.MapAdminStockEndpoints();
adminApi.MapAdminSaleEndpoints();
adminApi.MapAdminSaleReturnEndpoints();
adminApi.MapAdminCustomerEndpoints();
adminApi.MapAdminWebOrderEndpoints();
adminApi.MapAdminSheinEndpoints();
adminApi.MapAdminCashEndpoints();
adminApi.MapAdminExpenseEndpoints();
adminApi.MapAdminFinanceEndpoints();
adminApi.MapAdminExportEndpoints();
adminApi.MapAdminCategoryEndpoints();
adminApi.MapAdminSettingsEndpoints();
adminApi.MapAdminFaqEndpoints();

app.Run();

// Visible para las pruebas de integración (WebApplicationFactory)
public partial class Program { }
