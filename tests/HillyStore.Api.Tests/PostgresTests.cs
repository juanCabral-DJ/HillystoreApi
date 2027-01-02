using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HillyStore.Api.Middlewares;
using HillyStore.Application.Common;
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

    [PostgresFact]
    public async Task SaleLifecycle_WorksOnPostgres()
    {
        using var factory = new ApiFactory(connection: _connection);
        var store = await StoreClient.CreateAsync(factory);
        var product = await store.CreateProductAsync(price: 1500, sizes: ["S", "M"]);
        await store.CountAsync(product, ("S", 2), ("M", 1));

        var sale = await store.SellAsync(new { items = new[] { StoreClient.Item(product, "S", 2) }, customer = new { name = "Ana", phone = "829-555-0001" }, payment = new { amount = 1000, method = "Efectivo" } });
        var id = sale.GetProperty("id").GetInt32();
        var receivables = await store.GetAsync("/api/admin/receivables");
        var listed = await store.GetAsync("/api/admin/sales?status=Pendiente&search=ana");
        var customers = await store.GetAsync("/api/admin/customers?search=829-555&filter=Deben");
        var summary = await store.GetAsync("/api/admin/customers/summary");
        await store.GetAsync("/api/admin/customers?filter=TarjetaCompleta");
        var categories = await store.GetAsync("/api/categories?audience=Mujeres");
        await store.GetAsync($"/api/admin/sales?from={DateTime.UtcNow:yyyy-MM-dd}&to={DateTime.UtcNow:yyyy-MM-dd}");
        foreach (var filter in new[] { "SinContar", "Bajo", "Agotado" })
        {
            await store.GetAsync($"/api/admin/products?stock={filter}&onOffer=true");
        }

        Assert.Equal(2000, receivables.GetProperty("totalBalance").GetDecimal());
        Assert.Equal(1, receivables.GetProperty("customers").GetProperty("totalCount").GetInt32());
        Assert.Equal(2, listed.GetProperty("items")[0].GetProperty("itemCount").GetInt32());
        Assert.Equal(2000, customers.GetProperty("items")[0].GetProperty("balance").GetDecimal());
        Assert.Equal(JsonValueKind.String, customers.GetProperty("items")[0].GetProperty("oldestDebtAt").ValueKind);
        Assert.Equal((2000m, 0m), (summary.GetProperty("totalBalance").GetDecimal(), summary.GetProperty("overdueBalance").GetDecimal()));
        Assert.Equal(1, categories.EnumerateArray().Sum(c => c.GetProperty("productCount").GetInt32()));
        Assert.Equal(1, (await store.GetAsync("/api/products?size=M")).GetProperty("totalCount").GetInt32());
        Assert.Equal(0, (await store.GetAsync("/api/products?size=S")).GetProperty("totalCount").GetInt32());

        var cancelled = await store.PostAsync($"/api/admin/sales/{id}/cancel", new { reason = "Se arrepintió", refundPayments = true, refundMethod = "Transferencia" });
        Assert.Equal("Anulada", cancelled.GetProperty("status").GetString());
        Assert.Equal(2, await store.QuantityAsync(product, "S"));

        await store.PostAsync($"/api/admin/products/{product}/stock/exits", new { lines = new[] { new { size = "S", quantity = 1 } }, reason = "DevolucionProveedor" });
        var movements = await store.GetAsync($"/api/admin/products/{product}/stock/movements");
        Assert.Equal("DevolucionProveedor", movements.GetProperty("items")[0].GetProperty("reason").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await store.Http.DeleteAsync($"/api/admin/products/{product}")).StatusCode);
        var kept = (await store.GetAsync($"/api/admin/sales/{id}")).GetProperty("items")[0];
        Assert.Equal(JsonValueKind.Null, kept.GetProperty("productId").ValueKind);
        Assert.Equal("Blusa", kept.GetProperty("description").GetString());
    }

    [PostgresFact]
    public async Task Finance_WorksOnPostgres()
    {
        using var factory = new ApiFactory(connection: _connection);
        var store = await StoreClient.CreateAsync(factory);
        var product = await store.CreateProductAsync(price: 100, sizes: ["S"], cost: 40);
        await store.CountAsync(product, ("S", 5));
        var sale = await store.SellAsync(new { items = new[] { StoreClient.Item(product, "S", 3) }, payment = new { amount = 300, method = "Efectivo" } });
        await store.PostAsync($"/api/admin/sales/{sale.GetProperty("id").GetInt32()}/returns", new
        {
            items = new[] { new { saleItemId = sale.GetProperty("items")[0].GetProperty("id").GetInt32(), quantity = 1 } }, reason = "Talla", refundMethod = "Efectivo"
        });
        await store.PostAsync("/api/admin/expenses", new { amount = 50, category = "Transporte", method = "Efectivo" });
        var recurring = await store.PostAsync("/api/admin/recurring-expenses", new { amount = 10, category = "Alquiler", method = "Efectivo", dayOfMonth = 31, startsOn = StoreClock.Today.AddMonths(-2) });
        await store.PutAsync($"/api/admin/recurring-expenses/{recurring.GetProperty("id").GetInt32()}", new { amount = 10, category = "Alquiler", method = "Efectivo", dayOfMonth = 15, isActive = true });

        var summary = await store.GetAsync("/api/admin/finance/summary");
        var current = summary.GetProperty("current");
        Assert.Equal((200m, 200m, 80m), (current.GetProperty("sold").GetDecimal(), current.GetProperty("collected").GetDecimal(), current.GetProperty("costOfSales").GetDecimal()));
        Assert.Equal(3 * 40, summary.GetProperty("inventory").GetProperty("value").GetDecimal());
        Assert.Equal(2, (await store.GetAsync("/api/admin/finance/top-products"))[0].GetProperty("units").GetInt32());
        Assert.Equal(0, (await store.GetAsync("/api/admin/finance/idle-products?days=1")).GetArrayLength());
        Assert.Equal(0, (await store.GetAsync("/api/admin/sales?missingCost=true")).GetProperty("totalCount").GetInt32());
        await store.GetAsync("/api/admin/expenses?category=Transporte");
    }

    [PostgresFact]
    public async Task OrdersCashAndExcel_WorkOnPostgres()
    {
        using var factory = new ApiFactory(connection: _connection);
        var store = await StoreClient.CreateAsync(factory);
        var web = await store.PostAsync("/api/orders", new { name = "Ana", phone = "8295551234", items = new[] { new { kind = "Shein", link = "https://shein.com/x", quantity = 1 } } });
        var sale = await store.SellAsync(new
        {
            customer = new { name = "Ana", phone = "8295551234" }, items = new[] { StoreClient.Shein(100) },
            payment = new { amount = 20, method = "Efectivo" }, webOrderId = web.GetProperty("number").GetInt32()
        });
        var item = sale.GetProperty("items")[0].GetProperty("id").GetInt32();
        Assert.Equal(1, (await store.GetAsync("/api/admin/shein-orders/summary")).GetProperty("toBuyWithoutDeposit").GetInt32());
        var buy = new { items = new[] { new { saleItemId = item, unitCost = 40 } }, supplierOrderNumber = "GSH1", purchasedOn = StoreClock.Today.AddDays(-30) };
        await store.PostAsync("/api/admin/shein-orders/purchase", buy);
        await store.PostAsync("/api/admin/shein-orders/status", new { saleItemIds = new[] { item }, status = "PorComprar" });
        var purchase = await store.PostAsync("/api/admin/shein-orders/purchase", buy);
        Assert.Equal(1, (await store.GetAsync("/api/admin/shein-purchases?open=true")).GetProperty("totalCount").GetInt32());
        await store.PostAsync($"/api/admin/shein-purchases/{purchase.GetProperty("id").GetInt32()}/status", new { status = "EnCamino" });
        Assert.Equal(1, (await store.GetAsync("/api/admin/shein-orders?late=true&search=gsh1")).GetProperty("totalCount").GetInt32());
        Assert.Equal(1, (await store.GetAsync("/api/admin/web-orders?status=Confirmado&search=ana")).GetProperty("totalCount").GetInt32());
        Assert.Equal(0, (await store.GetAsync("/api/admin/web-orders?status=Caducado")).GetProperty("totalCount").GetInt32());

        var closing = await store.PostAsync("/api/admin/cash/closings", new { countedAmount = 20, openingAmount = 0 });
        Assert.Equal(0, closing.GetProperty("difference").GetDecimal());
        Assert.Equal(20, (await store.GetAsync("/api/admin/cash")).GetProperty("expected").GetDecimal());

        await store.PostAsync($"/api/admin/sales/{sale.GetProperty("id").GetInt32()}/cancel", new { reason = "x", refundPayments = false, sheinItems = new[] { new { saleItemId = item, outcome = "Perdida" } } });
        Assert.Equal(40, (await store.GetAsync("/api/admin/finance/summary")).GetProperty("current").GetProperty("stockLosses").GetDecimal());
        Assert.Equal(HttpStatusCode.OK, (await store.Http.GetAsync("/api/admin/exports/excel")).StatusCode);
    }

    // --- Errores y extremos ---

    [PostgresFact]
    public async Task ConcurrentWebOrderConfirmations_CreateOneSale()
    {
        using var factory = new ApiFactory(connection: _connection);
        var store = await StoreClient.CreateAsync(factory);
        var web = await store.PostAsync("/api/orders", new { name = "Ana", phone = "8295551234", items = new[] { new { kind = "Shein", link = "https://shein.com/x", quantity = 1 } } });
        var body = new { items = new[] { StoreClient.Shein(100) }, payment = new { amount = 100, method = "Efectivo" }, webOrderId = web.GetProperty("number").GetInt32() };

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => store.Http.PostAsJsonAsync("/api/admin/sales", body)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(1, (await store.GetAsync("/api/admin/sales")).GetProperty("totalCount").GetInt32());
    }

    [PostgresFact]
    public async Task ConcurrentClosings_SaveOne()
    {
        using var factory = new ApiFactory(connection: _connection);
        var store = await StoreClient.CreateAsync(factory);

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ =>
            store.Http.PostAsJsonAsync("/api/admin/cash/closings", new { countedAmount = 20, openingAmount = 20 })));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.All(responses, r => Assert.NotEqual(HttpStatusCode.InternalServerError, r.StatusCode));
    }

    [PostgresFact]
    public async Task AddOrdersAndCash_TracksExistingSheinSales()
    {
        await using var context = CreateContext();
        await context.GetService<IMigrator>().MigrateAsync("AddFinance");
        await context.Database.ExecuteSqlRawAsync("""
            INSERT INTO sales (sold_at, subtotal, discount_amount, returned_amount, total, paid_amount, refunded_amount, stamps_earned, stamps_spent, created_at, cancelled_at)
            VALUES (now(), 100, 0, 0, 100, 0, 0, 0, 0, now(), NULL), (now(), 70, 0, 0, 70, 0, 0, 0, 0, now(), now());
            INSERT INTO sale_items (sale_id, kind, description, quantity, regular_price, unit_price, discount_amount, total, stock_deducted, returned_quantity, recovered_quantity)
            SELECT id, k, 'x', 1, 1, 1, 0, 1, false, 0, 0 FROM sales, (VALUES ('Shein'), ('Inventario')) AS kinds(k);
            """);

        await context.Database.MigrateAsync();

        var order = Assert.Single(await context.SheinOrders.Include(o => o.SaleItem.Sale).ToListAsync());
        Assert.Equal((SheinStatus.PorComprar, 100m), (order.Status, order.SaleItem.Sale.Total));
    }

    [PostgresFact]
    public async Task AddFinance_ConvertsRefundsOfSalesAlreadyCancelled()
    {
        await using var context = CreateContext();
        await context.GetService<IMigrator>().MigrateAsync("AddSalesInventoryAndLoyalty");
        await context.Database.ExecuteSqlRawAsync("""
            INSERT INTO sales (sold_at, subtotal, discount_amount, total, paid_amount, refunded_amount, stamps_earned, stamps_spent, created_at, cancelled_at)
            VALUES (now(), 100, 0, 100, 100, 100, 0, 0, now(), now()), (now(), 70, 0, 70, 70, 0, 0, 0, now(), now());
            INSERT INTO sale_payments (sale_id, amount, method, paid_at, created_at) SELECT id, total, 'Transferencia', now(), now() FROM sales;
            """);

        await context.Database.MigrateAsync();

        var sales = await context.Sales.Include(s => s.Refunds).OrderByDescending(s => s.Total).ToListAsync();
        Assert.Equal((0m, 70m), (sales[0].PaidAmount, sales[1].PaidAmount));
        var refund = Assert.Single(sales[0].Refunds);
        Assert.Equal((100m, PaymentMethod.Transferencia), (refund.Amount, refund.Method));
        Assert.Empty(sales[1].Refunds);
    }

    [PostgresFact]
    public async Task ConcurrentReturns_NeverReturnMoreThanSold()
    {
        using var factory = new ApiFactory(connection: _connection);
        var store = await StoreClient.CreateAsync(factory);
        var product = await store.CreateProductAsync();
        await store.CountAsync(product, (null, 2));
        var sale = await store.SellAsync(new { items = new[] { StoreClient.Item(product, quantity: 2) }, payment = new { amount = 200, method = "Efectivo" } });
        var body = new { items = new[] { new { saleItemId = sale.GetProperty("items")[0].GetProperty("id").GetInt32(), quantity = 1 } }, reason = "Talla", refundMethod = "Efectivo" };

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => store.Http.PostAsJsonAsync($"/api/admin/sales/{sale.GetProperty("id").GetInt32()}/returns", body)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(1, await store.QuantityAsync(product));
    }

    [PostgresFact]
    public async Task ConcurrentSales_NeverSellTheLastUnitTwice()
    {
        using var factory = new ApiFactory(connection: _connection);
        var store = await StoreClient.CreateAsync(factory);
        var product = await store.CreateProductAsync();
        await store.CountAsync(product, (null, 1));
        var body = new { items = new[] { StoreClient.Item(product) }, payment = new { amount = 100, method = "Efectivo" } };

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => store.Http.PostAsJsonAsync("/api/admin/sales", body)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.Created),
            r => Assert.True(r.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.BadRequest, $"{r.StatusCode}"));
        Assert.Equal(0, await store.QuantityAsync(product));
        Assert.Equal(1, (await store.GetAsync("/api/admin/sales")).GetProperty("totalCount").GetInt32());
    }

    [PostgresFact]
    public async Task ConcurrentPayments_NeverExceedTheTotal()
    {
        using var factory = new ApiFactory(connection: _connection);
        var store = await StoreClient.CreateAsync(factory);
        var product = await store.CreateProductAsync();
        var sale = await store.SellAsync(new { items = new[] { StoreClient.Item(product) }, customer = new { name = "Ana" } });
        var id = sale.GetProperty("id").GetInt32();

        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => store.Http.PostAsJsonAsync($"/api/admin/sales/{id}/payments", new { amount = 60, method = "Efectivo" })));

        var saved = await store.GetAsync($"/api/admin/sales/{id}");
        Assert.Equal(60, saved.GetProperty("paidAmount").GetDecimal());
        Assert.Equal(1, saved.GetProperty("payments").GetArrayLength());
    }

    [PostgresFact]
    public async Task AddSales_LeavesExistingProductsUncountedAndAvailable()
    {
        await using var context = CreateContext();
        await context.GetService<IMigrator>().MigrateAsync("AddCategoryAudience");
        await context.Database.ExecuteSqlRawAsync("""
            INSERT INTO categories (name, slug, uses_sizes, sort_order, is_active, created_at) VALUES ('Vestidos', 'vestidos', true, 1, true, now());
            INSERT INTO products (category_id, name, slug, price, audience, is_available, is_featured, created_at, updated_at)
            SELECT id, 'Viejo', 'viejo', 100, 'Mujeres', true, false, now(), now() FROM categories;
            INSERT INTO product_sizes (product_id, label, in_stock) SELECT id, 'M', true FROM products;
            INSERT INTO store_settings (whatsapp_number, address, opens_at, closes_at, instagram_url, deposit_percentage, shein_min_days, shein_max_days)
            VALUES ('8295550000', 'Baní', '09:00', '17:00', 'https://instagram.com/x', 50, 15, 20);
            """);

        using var factory = new ApiFactory(connection: _connection);
        var store = await StoreClient.CreateAsync(factory);

        var product = (await store.GetAsync("/api/admin/products?stock=SinContar")).GetProperty("items")[0];
        Assert.Equal(JsonValueKind.Null, product.GetProperty("sizes")[0].GetProperty("quantity").ValueKind);
        Assert.Equal("M", (await store.GetAsync("/api/products")).GetProperty("items")[0].GetProperty("availableSizes")[0].GetString());
        var loyalty = await store.GetAsync("/api/admin/loyalty/settings");
        Assert.False(loyalty.GetProperty("enabled").GetBoolean());
        Assert.Equal(10, loyalty.GetProperty("stampsRequired").GetInt32());
    }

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
        await context.GetService<IMigrator>().MigrateAsync("InitialCreate");
        await context.Database.ExecuteSqlRawAsync("ALTER TABLE categories DROP COLUMN image_url; DROP TABLE \"__EFMigrationsHistory\"");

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
