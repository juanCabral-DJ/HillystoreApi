using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HillyStore.Api.Middlewares;
using HillyStore.Domain.Entities;
using HillyStore.Domain.Enums;
using HillyStore.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace HillyStore.Api.Tests;

/// <summary>Se omite si no se define TEST_POSTGRES (cadena de conexión a un servidor de pruebas).</summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public static readonly string? Server = Environment.GetEnvironmentVariable("TEST_POSTGRES");

    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Server))
        {
            Skip = "Define TEST_POSTGRES para ejecutar esta prueba.";
        }
    }
}

public sealed class PostgresTests : IAsyncLifetime
{
    // Cada prueba usa su propia base temporal
    private readonly string _connection = new NpgsqlConnectionStringBuilder(PostgresFactAttribute.Server)
    {
        Database = $"hillystore_test_{Guid.NewGuid():N}",
        Pooling = false
    }.ConnectionString;

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using var context = CreateContext();
        await context.Database.EnsureDeletedAsync();
    }

    private AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_connection).Options);

    // --- Flujos correctos ---

    [PostgresFact]
    public async Task Startup_CreatesDatabaseAndAppliesMigrations()
    {
        using var factory = new ApiFactory(connection: _connection);

        Assert.Equal(HttpStatusCode.OK, (await factory.CreateClient().GetAsync("/health/ready")).StatusCode);
        await using var context = CreateContext();
        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
    }

    [PostgresFact]
    public async Task UpdateProduct_CanKeepTheSameSizes()
    {
        using var factory = new ApiFactory(connection: _connection);
        var client = factory.CreateClient();
        await ApiFactory.AuthenticateAsync(client);
        var body = new
        {
            name = "Vestido", price = 100, audience = "Mujeres", categoryId = 1, isAvailable = true, isFeatured = false,
            sizes = new[] { new { label = "S", inStock = true }, new { label = "M", inStock = false } }
        };
        var created = await (await client.PostAsJsonAsync("/api/admin/products", body)).Content.ReadFromJsonAsync<JsonElement>();

        var response = await client.PutAsJsonAsync($"/api/admin/products/{created.GetProperty("id").GetInt32()}", body);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // --- Errores y extremos ---

    [PostgresFact]
    public async Task AddCategoryAudience_KeepsExistingCategories()
    {
        await using var context = CreateContext();
        await context.GetService<IMigrator>().MigrateAsync("InitialCreate");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO categories (name, slug, uses_sizes, sort_order, is_active, created_at) VALUES ('Vestidos', 'vestidos', true, 1, true, now()), ('Camisas', 'camisas', true, 2, true, now())");

        await context.Database.MigrateAsync();

        var categories = await context.Categories.OrderBy(c => c.SortOrder).ToListAsync();
        Assert.Equal(new Audience?[] { Audience.Mujeres, null }, categories.Select(c => c.Audience));
    }

    [PostgresFact]
    public async Task Startup_DoesNotTouchDatabasesWithoutMigrationHistory_UntilBaselined()
    {
        await using var context = CreateContext();
        await context.Database.EnsureCreatedAsync();
        await context.Database.ExecuteSqlRawAsync("ALTER TABLE categories DROP COLUMN image_url, DROP COLUMN audience");

        using (var factory = new ApiFactory(connection: _connection))
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await factory.CreateClient().GetAsync("/health/ready")).StatusCode);
        }

        var script = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "baseline-existing-database.sql"));
        await context.Database.ExecuteSqlRawAsync(script);

        using (var factory = new ApiFactory(connection: _connection))
        {
            var client = factory.CreateClient();
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/categories")).StatusCode);
        }
    }

    [PostgresFact]
    public async Task UniqueViolation_ReturnsConflict()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
        var middleware = new GlobalExceptionHandlerMiddleware(
            async _ =>
            {
                context.Categories.Add(new Category { Name = "A", Slug = "igual" });
                context.Categories.Add(new Category { Name = "B", Slug = "igual" });
                await context.SaveChangesAsync();
            },
            NullLogger<GlobalExceptionHandlerMiddleware>.Instance,
            new HostingEnvironment { EnvironmentName = Environments.Production });
        var httpContext = new DefaultHttpContext();

        await middleware.InvokeAsync(httpContext);

        Assert.Equal(StatusCodes.Status409Conflict, httpContext.Response.StatusCode);
    }
}
