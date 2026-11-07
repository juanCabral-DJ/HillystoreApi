using HillyStore.Api.Endpoints.Admin;
using HillyStore.Api.Endpoints.Auth;
using HillyStore.Api.Endpoints.Public;
using HillyStore.Api.Middlewares;
using HillyStore.Application;
using HillyStore.Infrastructure;
using HillyStore.Infrastructure.Persistence.Seeders;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// 1. Inyección de dependencias (Clean Architecture)
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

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
            .AllowCredentials();
    });
});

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
app.UseMiddleware<GlobalExceptionHandlerMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "HillyStore API v1");
        c.RoutePrefix = "swagger";
    });
}

app.UseCors("FrontendPolicy");

// Servir archivos estáticos de fotos (/uploads/products/*.webp)
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();

// 6. Registro de Minimal APIs Públicas
var publicApi = app.MapGroup("/api");

publicApi.MapGroup("/products").MapProductEndpoints();
publicApi.MapGroup("/categories").MapCategoryEndpoints();
publicApi.MapGroup("/settings").MapSettingsEndpoints();
publicApi.MapGroup("/faqs").MapFaqEndpoints();
publicApi.MapGroup("/auth").MapAuthEndpoints();

// 7. Registro de Minimal APIs Privadas (Panel Administrativo)
var adminApi = publicApi.MapGroup("/admin").RequireAuthorization();

adminApi.MapAdminProductEndpoints();
adminApi.MapAdminCategoryEndpoints();
adminApi.MapAdminSettingsEndpoints();
adminApi.MapAdminFaqEndpoints();

app.Run();
