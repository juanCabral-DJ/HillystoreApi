using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HillyStore.Application.Orders;
using HillyStore.Domain.Entities;
using HillyStore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static HillyStore.Api.Tests.StoreClient;

namespace HillyStore.Api.Tests;

public sealed class WebOrderTests : IAsyncLifetime
{
    private const string Url = "/api/orders";
    private readonly ApiFactory _factory = new();
    private StoreClient _store = null!;
    private HttpClient _visitor = null!;

    public async Task InitializeAsync()
    {
        _store = await StoreClient.CreateAsync(_factory);
        _visitor = _factory.CreateClient();
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private static object Order(object item, Guid? requestId = null) =>
        new { name = "Ana", phone = "+1 (829) 555-1234", items = new[] { item }, requestId };

    private static object Shein(string? link = "https://es.shein.com/vestido.html") =>
        new { kind = "Shein", link, size = "m", quantity = 1 };

    private async Task<int> OrderAsync(object item)
    {
        var response = await _visitor.PostAsJsonAsync(Url, Order(item));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("number").GetInt32();
    }

    private object Sale(int webOrderId, int productId) => new
    {
        customer = new { name = "Ana", phone = "8295551234" }, items = new[] { Item(productId, quantity: 2) }, webOrderId
    };

    // --- Flujos correctos ---

    [Fact]
    public async Task Order_DoesNotTouchStock_UntilItBecomesASale()
    {
        var product = await _store.CreateProductAsync(price: 100);
        await _store.CountAsync(product, (null, 5));
        var id = await OrderAsync(Item(product, quantity: 2));
        Assert.Equal(5, await _store.QuantityAsync(product));

        var sale = await _store.SellAsync(Sale(id, product));

        var order = await _store.GetAsync($"/api/admin/web-orders/{id}");
        Assert.Equal(("Confirmado", sale.GetProperty("id").GetInt32()), (order.GetProperty("status").GetString(), order.GetProperty("saleId").GetInt32()));
        Assert.Equal(sale.GetProperty("customerId").GetInt32(), order.GetProperty("customerId").GetInt32());
        Assert.Equal(3, await _store.QuantityAsync(product));
    }

    [Fact]
    public async Task SheinOrder_ReachesThePanelWithItsLink()
    {
        await OrderAsync(Shein());

        var item = (await _store.GetAsync("/api/admin/web-orders?status=Pendiente&search=829555")).GetProperty("items")[0].GetProperty("items")[0];

        Assert.Equal(("https://es.shein.com/vestido.html", "M"), (item.GetProperty("link").GetString(), item.GetProperty("size").GetString()));
        Assert.Equal(JsonValueKind.Null, item.GetProperty("quotedPrice").ValueKind);
    }

    // --- Errores y extremos ---

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,x")]
    [InlineData("shein.com/vestido")]
    [InlineData("https://shein.com/a\u0000b")]
    [InlineData("")]
    public async Task Order_RejectsUnsafeLinks(string link)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _visitor.PostAsJsonAsync(Url, Order(Shein(link)))).StatusCode);
    }

    [Theory]
    [InlineData("""{"name":"","phone":"8295551234","items":[{"kind":"Shein","link":"https://shein.com","quantity":1}]}""")]
    [InlineData("""{"name":"Ana\u0000","phone":"8295551234","items":[{"kind":"Shein","link":"https://shein.com","quantity":1}]}""")]
    [InlineData("""{"name":"Ana","phone":"123","items":[{"kind":"Shein","link":"https://shein.com","quantity":1}]}""")]
    [InlineData("""{"name":"Ana","phone":"8295551234","items":[]}""")]
    [InlineData("""{"name":"Ana","phone":"8295551234","items":[null]}""")]
    [InlineData("""{"name":"Ana","phone":"8295551234"}""")]
    [InlineData("""{"name":"Ana","phone":"8295551234","items":[{"kind":"Shein","link":"https://shein.com","quantity":0}]}""")]
    [InlineData("""{"name":"Ana","phone":"8295551234","items":[{"kind":"Shein","link":"https://shein.com","quantity":2147483647}]}""")]
    [InlineData("""{"name":"Ana","phone":"8295551234","items":[{"kind":"Inventario","productId":999999,"quantity":1}]}""")]
    public async Task Order_RejectsInvalidData(string json)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _visitor.PostAsJsonAsync(Url, JsonDocument.Parse(json).RootElement)).StatusCode);
    }

    [Fact]
    public async Task SoldOutProduct_IsRejected_WithoutRevealingStock()
    {
        var soldOut = await _store.CreateProductAsync();
        await _store.CountAsync(soldOut, (null, 0));
        var scarce = await _store.CreateProductAsync();
        await _store.CountAsync(scarce, (null, 1));

        Assert.Equal(HttpStatusCode.BadRequest, (await _visitor.PostAsJsonAsync(Url, Order(Item(soldOut)))).StatusCode);
        var id = await OrderAsync(Item(scarce, quantity: 5)); // no dice al visitante que solo queda 1

        var item = (await _store.GetAsync($"/api/admin/web-orders/{id}")).GetProperty("items")[0];
        Assert.Equal(1, item.GetProperty("available").GetInt32());
    }

    [Fact]
    public async Task RepeatedRequest_KeepsOneOrder()
    {
        var body = Order(Shein(), Guid.NewGuid());
        await _visitor.PostAsJsonAsync(Url, body);
        Assert.Equal(HttpStatusCode.OK, (await _visitor.PostAsJsonAsync(Url, body)).StatusCode);

        Assert.Equal(1, (await _store.GetAsync("/api/admin/web-orders")).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task TooManyOrders_AreLimited()
    {
        var responses = new List<HttpStatusCode>();
        for (var i = 0; i < 11; i++)
        {
            responses.Add((await _visitor.PostAsJsonAsync(Url, Order(Shein()))).StatusCode);
        }

        Assert.Equal(10, responses.Count(s => s == HttpStatusCode.Created));
        Assert.Equal(HttpStatusCode.TooManyRequests, responses[^1]);
    }

    [Fact]
    public async Task ResolvedOrder_CannotBeUsedAgain()
    {
        var product = await _store.CreateProductAsync();
        await _store.CountAsync(product, (null, 10));
        var (sold, rejected) = (await OrderAsync(Item(product)), await OrderAsync(Item(product)));
        await _store.SellAsync(Sale(sold, product));
        await _store.PostAsync($"/api/admin/web-orders/{rejected}/reject", new { reason = "Falso" });

        foreach (var id in new[] { sold, rejected, 9999 })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await _store.Http.PostAsJsonAsync("/api/admin/sales", Sale(id, product))).StatusCode);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await _store.Http.PostAsJsonAsync($"/api/admin/web-orders/{sold}/reject", new { reason = "x" })).StatusCode);
        Assert.Equal(8, await _store.QuantityAsync(product));
    }

    [Fact]
    public async Task OldOrders_Expire_AndAreDeletedUnlessSold()
    {
        var product = await _store.CreateProductAsync();
        await _store.CountAsync(product, (null, 10));
        var (expired, old, sold) = (await OrderAsync(Item(product)), await OrderAsync(Item(product)), await OrderAsync(Item(product)));
        await _store.SellAsync(Sale(sold, product));
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var order in await context.WebOrders.ToListAsync())
        {
            order.CreatedAt = DateTime.UtcNow - (order.Id == expired ? WebOrder.Lifetime : WebOrderCleanup.Retention) - TimeSpan.FromMinutes(1);
        }

        await context.SaveChangesAsync();

        Assert.Equal(1, await WebOrderCleanup.DeleteOldAsync(context, DateTime.UtcNow, default));
        Assert.Equal("Caducado", (await _store.GetAsync($"/api/admin/web-orders/{expired}")).GetProperty("status").GetString());
        Assert.Equal(0, (await _store.GetAsync("/api/admin/web-orders?status=Pendiente")).GetProperty("totalCount").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await _store.Http.GetAsync($"/api/admin/web-orders/{old}")).StatusCode);
        await _store.GetAsync($"/api/admin/web-orders/{sold}");
    }

    [Theory]
    [InlineData("/api/admin/web-orders")]
    [InlineData("/api/admin/shein-orders")]
    [InlineData("/api/admin/shein-orders/summary")]
    [InlineData("/api/admin/shein-purchases")]
    [InlineData("/api/admin/cash")]
    [InlineData("/api/admin/cash/closings")]
    [InlineData("/api/admin/exports/excel")]
    public async Task Panel_RequiresLogin(string url)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _visitor.GetAsync(url)).StatusCode);
    }
}
