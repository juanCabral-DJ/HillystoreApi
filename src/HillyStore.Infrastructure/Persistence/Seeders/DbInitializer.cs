using HillyStore.Application.Common.Interfaces;
using HillyStore.Domain.Entities;
using HillyStore.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace HillyStore.Infrastructure.Persistence.Seeders;

public class DbInitializer
{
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
            await EnsureDatabaseCreatedAsync();
            await _context.Database.EnsureCreatedAsync();

            // 1. Categorías iniciales
            if (!await _context.Categories.AnyAsync())
            {
                var categories = new List<Category>
                {
                    new() { Name = "Vestidos", Slug = "vestidos", UsesSizes = true, SortOrder = 1, IsActive = true },
                    new() { Name = "Camisas", Slug = "camisas", UsesSizes = true, SortOrder = 2, IsActive = true },
                    new() { Name = "Tops & Blusas", Slug = "tops-blusas", UsesSizes = true, SortOrder = 3, IsActive = true },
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
                    WhatsAppNumber = "8295551234",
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

            // 3. Usuario Administrador Inicial
            if (!await _context.AdminUsers.AnyAsync())
            {
                var defaultPassword = Environment.GetEnvironmentVariable("ADMIN_DEFAULT_PASSWORD") ?? "AdminHilly2026!";
                var admin = new AdminUser
                {
                    Email = "admin@hillystore.com",
                    DisplayName = "Dueña HillyStore",
                    PasswordHash = _passwordHasher.HashPassword(defaultPassword),
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };

                await _context.AdminUsers.AddAsync(admin);
                await _context.SaveChangesAsync();
                _logger.LogInformation("Usuario administrador inicial sembrado: admin@hillystore.com.");
            }

            // 4. Preguntas Frecuentes (FAQs)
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

            // 5. Prendas de demostración iniciales
            if (!await _context.Products.AnyAsync())
            {
                var vestidosCat = await _context.Categories.FirstAsync(c => c.Slug == "vestidos");
                var camisasCat = await _context.Categories.FirstAsync(c => c.Slug == "camisas");

                var product1 = new Product
                {
                    CategoryId = vestidosCat.Id,
                    Name = "Vestido Corto Satinado Drapeado",
                    Slug = "vestido-corto-satinado-drapeado",
                    Description = "Vestido elegante satinado con drapeado lateral favorecedor. Ideal para salidas nocturnas y ocasiones especiales en Baní.",
                    Price = 1450,
                    Audience = Audience.Mujeres,
                    IsAvailable = true,
                    IsFeatured = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                    Sizes = new List<ProductSize>
                    {
                        new() { Label = "XS", InStock = true },
                        new() { Label = "S", InStock = true },
                        new() { Label = "M", InStock = true }
                    },
                    Images = new List<ProductImage>
                    {
                        new() { Url = "https://images.unsplash.com/photo-1572804013309-59a88b7e92f1?auto=format&fit=crop&w=700&q=80", SortOrder = 1, IsPrimary = true }
                    }
                };

                var product2 = new Product
                {
                    CategoryId = camisasCat.Id,
                    Name = "Camisa Lino Regular Fit Manga Larga",
                    Slug = "camisa-lino-regular-fit",
                    Description = "Camisa confeccionada en 100% lino de alta calidad, fresca y transpirable para el calor tropical.",
                    Price = 1650,
                    Audience = Audience.Hombres,
                    IsAvailable = true,
                    IsFeatured = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                    Sizes = new List<ProductSize>
                    {
                        new() { Label = "M", InStock = true },
                        new() { Label = "L", InStock = true },
                        new() { Label = "XL", InStock = false }
                    },
                    Images = new List<ProductImage>
                    {
                        new() { Url = "https://images.unsplash.com/photo-1602810318383-e386cc2a3ccf?auto=format&fit=crop&w=700&q=80", SortOrder = 1, IsPrimary = true }
                    }
                };

                await _context.Products.AddRangeAsync(product1, product2);
                await _context.SaveChangesAsync();
                _logger.LogInformation("Prendas de stock iniciales sembradas.");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ocurrió un error al sembrar la base de datos.");
        }
    }

    private async Task EnsureDatabaseCreatedAsync()
    {
        var connectionString = _configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString)) return;

        try
        {
            var builder = new NpgsqlConnectionStringBuilder(connectionString);
            var targetDatabase = builder.Database;

            if (string.IsNullOrWhiteSpace(targetDatabase)) return;

            // Conectar a la base de datos administrativa 'postgres' para verificar y crear la BD si no existe
            builder.Database = "postgres";

            await using var conn = new NpgsqlConnection(builder.ConnectionString);
            await conn.OpenAsync();

            await using var checkCmd = new NpgsqlCommand(
                $"SELECT 1 FROM pg_database WHERE datname = '{targetDatabase}';", conn);
            var exists = await checkCmd.ExecuteScalarAsync();

            if (exists == null)
            {
                _logger.LogInformation("La base de datos '{TargetDatabase}' no existe en PostgreSQL. Creándola automáticamente...", targetDatabase);
                await using var createCmd = new NpgsqlCommand(
                    $"CREATE DATABASE \"{targetDatabase}\";", conn);
                await createCmd.ExecuteNonQueryAsync();
                _logger.LogInformation("Base de datos '{TargetDatabase}' creada exitosamente.", targetDatabase);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Verificación/creación automática de base de datos finalizada: {Message}", ex.Message);
        }
    }
}
