using System.Security.Claims;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Infrastructure.Persistence;
using HillyStore.Infrastructure.Persistence.Seeders;
using HillyStore.Infrastructure.Security;
using HillyStore.Infrastructure.Spreadsheets;
using HillyStore.Infrastructure.Storage;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace HillyStore.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");

        services.AddDbContext<AppDbContext>(options =>
        {
            if (!string.IsNullOrEmpty(connectionString))
            {
                options.UseNpgsql(connectionString, npgsql =>
                {
                    npgsql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
                    // Una consulta por colección: varias listas en un solo JOIN multiplican las filas
                    npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
                });
            }
            else
            {
                // Fallback de desarrollo a InMemory si aún no se ha configurado PostgreSQL
                options.UseInMemoryDatabase("HillyStoreDb");
            }
        });

        services.AddScoped<IAppDbContext>(provider => provider.GetRequiredService<AppDbContext>());
        services.AddScoped<DbInitializer>();
        services.AddScoped<IPasswordHasher, PasswordHasher>();
        services.AddScoped<IJwtService, JwtService>();
        services.AddSingleton<ISpreadsheetWriter, ExcelWriter>();
        services.AddScoped<IImageStorageService, LocalImageStorageService>();

        // Configuración de Autenticación JWT Bearer
        var jwtOptions = JwtOptions.FromConfiguration(configuration);
        services.AddSingleton(jwtOptions);

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.RequireHttpsMetadata = false;
            options.SaveToken = true;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = jwtOptions.SigningKey,
                ValidateIssuer = true,
                ValidIssuer = jwtOptions.Issuer,
                ValidateAudience = true,
                ValidAudience = jwtOptions.Audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            };
            options.Events = new JwtBearerEvents { OnTokenValidated = RejectRevokedSessionAsync };
        });

        services.AddAuthorization();

        return services;
    }

    // La firma sola no basta: el token deja de valer si la cuenta se desactiva o cambia de contraseña
    private static async Task RejectRevokedSessionAsync(TokenValidatedContext context)
    {
        var services = context.HttpContext.RequestServices;
        var session = context.Principal!;

        var admin = int.TryParse(session.FindFirstValue(ClaimTypes.NameIdentifier), out var adminId)
            ? await services.GetRequiredService<IAppDbContext>().AdminUsers
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == adminId, context.HttpContext.RequestAborted)
            : null;

        if (!services.GetRequiredService<IJwtService>().IsSessionValid(session, admin))
        {
            context.Fail("La sesión ya no es válida.");
        }
    }
}
