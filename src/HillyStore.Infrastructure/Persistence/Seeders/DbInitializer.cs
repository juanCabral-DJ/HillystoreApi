using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.DTOs;
using HillyStore.Application.Validators;
using HillyStore.Domain.Entities;
using HillyStore.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace HillyStore.Infrastructure.Persistence.Seeders;

public class DbInitializer
{
    private const string FallbackAdminEmail = "admin@hillystore.com";
    private const int MaxAdminEmailLength = 150; // columna varchar(150)

    private readonly AppDbContext _context;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IConfiguration _configuration;
    private readonly ILogger<DbInitializer> _logger;

    public DbInitializer(AppDbContext context, IPasswordHasher passwordHasher, IConfiguration configuration, ILogger<DbInitializer> logger)
    {
        _context = context;
        _passwordHasher = passwordHasher;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task SeedAsync()
    {
        try
        {
            await ApplyMigrationsAsync();

            // 1. Categorías iniciales
            if (!await _context.Categories.AnyAsync())
            {
                var categories = new List<Category>
                {
                    new() { Name = "Vestidos", Slug = "vestidos", Audience = Audience.Mujeres, UsesSizes = true, SortOrder = 1, IsActive = true },
                    new() { Name = "Camisas", Slug = "camisas", UsesSizes = true, SortOrder = 2, IsActive = true },
                    new() { Name = "Tops & Blusas", Slug = "tops-blusas", Audience = Audience.Mujeres, UsesSizes = true, SortOrder = 3, IsActive = true },
                    new() { Name = "Pantalones & Jeans", Slug = "pantalones", UsesSizes = true, SortOrder = 4, IsActive = true },
                    new() { Name = "Polos & T-Shirts", Slug = "polos-t-shirts", UsesSizes = true, SortOrder = 5, IsActive = true },
                    new() { Name = "Conjuntos & Blazers", Slug = "conjuntos-blazers", UsesSizes = true, SortOrder = 6, IsActive = true },
                    new() { Name = "Shorts & Bermudas", Slug = "shorts-bermudas", UsesSizes = true, SortOrder = 7, IsActive = true },
                    new() { Name = "Accesorios", Slug = "accesorios", UsesSizes = false, SortOrder = 8, IsActive = true },
                    new() { Name = "Colonias & Splashes", Slug = "colonias", UsesSizes = false, SortOrder = 9, IsActive = true }
                };

                await _context.Categories.AddRangeAsync(categories);
                await _context.SaveChangesAsync();
                _logger.LogInformation("Categorías iniciales sembradas con éxito.");
            }

            // 2. Ajustes de la tienda (Baní)
            if (!await _context.StoreSettings.AnyAsync())
            {
                var settings = new StoreSettings
                {
                    WhatsAppNumber = "8097783748",
                    Address = "Calle 0001, El Llano, Baní, República Dominicana",
                    OpensAt = "09:00",
                    ClosesAt = "17:00",
                    InstagramUrl = "https://instagram.com/hillystore",
                    FacebookUrl = null,
                    TikTokUrl = null,
                    DepositPercentage = 50,
                    SheinMinDays = 15,
                    SheinMaxDays = 20
                };

                await _context.StoreSettings.AddAsync(settings);
                await _context.SaveChangesAsync();
                _logger.LogInformation("Ajustes de la tienda inicializados.");
            }

            // 3. Preguntas Frecuentes (FAQs)
            if (!await _context.Faqs.AnyAsync())
            {
                var faqs = new List<Faq>
                {
                    new()
                    {
                        Question = "¿Cómo funcionan los pedidos por encargo de Shein?",
                        Answer = "Copias el link o código de la prenda desde la app o web de Shein, seleccionas tu talla en nuestro formulario y nos envías el pedido por WhatsApp. Te confirmamos el total en pesos dominicanos (RD$), abonas el 50% de anticipo por transferencia bancaria (Banreservas, Banco Popular o BHD) o en efectivo en nuestra tienda física en Baní, y tu pedido llega en 15 a 20 días.",
                        SortOrder = 1,
                        IsActive = true
                    },
                    new()
                    {
                        Question = "¿Las prendas en stock están disponibles para entrega inmediata?",
                        Answer = "Sí, todas las prendas de nuestro catálogo en stock están físicamente en nuestra tienda en Baní (Calle 0001, El Llano). Puedes probártelas hoy mismo o pedir con envío local a domicilio.",
                        SortOrder = 2,
                        IsActive = true
                    },
                    new()
                    {
                        Question = "¿Cuáles métodos de pago aceptan?",
                        Answer = "Aceptamos transferencias bancarias directas a Banreservas, Banco Popular Dominicano y Banco BHD, así como pagos en efectivo al retirar en tienda.",
                        SortOrder = 3,
                        IsActive = true
                    },
                    new()
                    {
                        Question = "¿Tienen envíos fuera de Baní?",
                        Answer = "Entregamos de forma prioritaria en Baní y zonas aledañas. Para otras provincias coordinamos por WhatsApp a través de servicios de paquetería local (Caribe Tours, Metro o similares).",
                        SortOrder = 4,
                        IsActive = true
                    }
                };

                await _context.Faqs.AddRangeAsync(faqs);
                await _context.SaveChangesAsync();
                _logger.LogInformation("Preguntas frecuentes iniciales sembradas.");
            }

            // 4. Usuario Administrador Inicial
            if (!await _context.AdminUsers.AnyAsync())
            {
                var defaultPassword = _configuration["ADMIN_DEFAULT_PASSWORD"];
                if (string.IsNullOrWhiteSpace(defaultPassword) || defaultPassword.Length < ChangePasswordRequestValidator.MinPasswordLength)
                {
                    throw new InvalidOperationException(
                        $"No hay administradores y 'ADMIN_DEFAULT_PASSWORD' falta o tiene menos de {ChangePasswordRequestValidator.MinPasswordLength} caracteres. Configúralo y reinicia la API (ver README).");
                }

                var configuredEmail = _configuration["ADMIN_DEFAULT_EMAIL"];
                if (string.IsNullOrWhiteSpace(configuredEmail))
                {
                    _logger.LogWarning("Falta 'ADMIN_DEFAULT_EMAIL': el administrador se crea con {Email}, que es público en el repositorio.", FallbackAdminEmail);
                    configuredEmail = FallbackAdminEmail;
                }

                var email = configuredEmail.Trim().ToLowerInvariant();

                // Mismas reglas que el login: un correo que no las cumpla dejaría la cuenta sin acceso
                if (email.Length > MaxAdminEmailLength || !new AuthLoginRequestValidator().Validate(new AuthLoginRequest(email, defaultPassword)).IsValid)
                {
                    throw new InvalidOperationException(
                        $"'ADMIN_DEFAULT_EMAIL' no es un correo válido de hasta {MaxAdminEmailLength} caracteres. Corrígelo y reinicia la API (ver README).");
                }

                var admin = new AdminUser
                {
                    Email = email,
                    DisplayName = "Dueña HillyStore",
                    PasswordHash = _passwordHasher.HashPassword(defaultPassword),
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };

                await _context.AdminUsers.AddAsync(admin);
                await _context.SaveChangesAsync();
                _logger.LogInformation("Usuario administrador inicial sembrado: {Email}.", email);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ocurrió un error al sembrar la base de datos.");
        }
    }

    private async Task ApplyMigrationsAsync()
    {
        if (!_context.Database.IsRelational())
        {
            await _context.Database.EnsureCreatedAsync();
            return;
        }

        // Bases creadas con EnsureCreated: tienen tablas pero no historial de migraciones
        var creator = _context.GetService<IRelationalDatabaseCreator>();
        if (await creator.ExistsAsync() && !(await _context.Database.GetAppliedMigrationsAsync()).Any()
            && await _context.Database.SqlQuery<bool>($"SELECT to_regclass('categories') IS NOT NULL AS \"Value\"").SingleAsync())
        {
            throw new InvalidOperationException(
                "La base de datos tiene tablas pero no historial de migraciones. Haz un respaldo y ejecuta scripts/baseline-existing-database.sql antes de reiniciar la API (ver README).");
        }

        // Crea la base de datos si no existe y aplica las migraciones pendientes
        await _context.Database.MigrateAsync();
    }
}
