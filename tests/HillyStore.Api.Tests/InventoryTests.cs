using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HillyStore.Application.Common;

namespace HillyStore.Api.Tests;

public sealed class InventoryTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();
    private StoreClient _store = null!;

    public async Task InitializeAsync() => _store = await StoreClient.CreateAsync(_factory);

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private async Task<JsonElement> PublicProductAsync(string query = "") =>
        (await _store.GetAsync($"/api/products{query}")).GetProperty("items")[0];

    // --- Flujos correctos ---

    [Fact]
    public async Task CountAndEntries_UpdateStockCostAndHistory()
    {
        var id = await _store.CreateProductAsync(sizes: ["S", "M"], cost: 40);
        await _store.CountAsync(id, ("s", 2), ("M", 0));

        var updated = await _store.PostAsync($"/api/admin/products/{id}/stock/entries", new { lines = new[] { new { size = "M", quantity = 5 } }, reason = "Compra", unitCost = 45.5 });
        var movements = await _store.GetAsync($"/api/admin/products/{id}/stock/movements");

        Assert.Equal(45.5m, updated.GetProperty("cost").GetDecimal());
        Assert.Equal(5, await _store.QuantityAsync(id, "M"));
        Assert.Equal(3, movements.GetProperty("totalCount").GetInt32());
        Assert.Equal("Entrada", movements.GetProperty("items")[0].GetProperty("type").GetString());
    }

    [Fact]
    public async Task Exit_SubtractsStock_AndKeepsReasonAndCost()
    {
        var id = await _store.CreateProductAsync(sizes: ["M"], cost: 40);
        await _store.CountAsync(id, ("M", 5));

        await _store.PostAsync($"/api/admin/products/{id}/stock/exits", new { lines = new[] { new { size = "M", quantity = 2 } }, reason = "Danada", note = "Mancha" });

        var movement = (await _store.GetAsync($"/api/admin/products/{id}/stock/movements")).GetProperty("items")[0];
        Assert.Equal(3, await _store.QuantityAsync(id, "M"));
        Assert.Equal(("Salida", "Danada", -2, 40m), (movement.GetProperty("type").GetString(), movement.GetProperty("reason").GetString(),
            movement.GetProperty("change").GetInt32(), movement.GetProperty("unitCost").GetDecimal()));
    }

    [Fact]
    public async Task ActiveOffer_ChangesThePublicPrice_ButNotTheAdminOne()
    {
        var id = await _store.CreateProductAsync(price: 1500);
        await _store.PutAsync($"/api/admin/products/{id}/offer", new { price = 1200, endsOn = StoreClock.Today });

        var item = await PublicProductAsync("?onOffer=true");

        Assert.Equal(1200, item.GetProperty("price").GetDecimal());
        Assert.Equal(1500, item.GetProperty("originalPrice").GetDecimal());
        Assert.Equal(1500, (await _store.GetAsync($"/api/admin/products/{id}")).GetProperty("price").GetDecimal());
    }

    // --- Errores y extremos ---

    [Theory]
    [InlineData(1, 5)]   // aún no empieza
    [InlineData(-5, -1)] // terminó ayer
    public async Task OfferOutsideItsDates_IsIgnored(int startsIn, int endsIn)
    {
        var id = await _store.CreateProductAsync(price: 1500);
        await _store.PutAsync($"/api/admin/products/{id}/offer", new { price = 1200, startsOn = StoreClock.Today.AddDays(startsIn), endsOn = StoreClock.Today.AddDays(endsIn) });

        Assert.Equal(1500, (await PublicProductAsync()).GetProperty("price").GetDecimal());
        Assert.Equal(0, (await _store.GetAsync("/api/products?onOffer=true")).GetProperty("totalCount").GetInt32());
    }

    [Theory]
    [InlineData("""{"price":0}""")]
    [InlineData("""{"price":100}""")] // igual al normal
    [InlineData("""{"price":10.123}""")]
    [InlineData("""{"price":50,"startsOn":"2027-02-02","endsOn":"2027-02-01"}""")]
    public async Task Offer_RejectsInvalidValues(string json)
    {
        var id = await _store.CreateProductAsync();
        var response = await _store.Http.PutAsJsonAsync($"/api/admin/products/{id}/offer", JsonDocument.Parse(json).RootElement);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Price_CannotDropBelowAnActiveOffer_ButCanBelowAnExpiredOne()
    {
        var id = await _store.CreateProductAsync(price: 100);
        await _store.PutAsync($"/api/admin/products/{id}/offer", new { price = 80 });
        var blocked = await _store.Http.PutAsJsonAsync($"/api/admin/products/{id}", StoreClient.ProductBody(price: 80));
        await _store.PutAsync($"/api/admin/products/{id}/offer", new { price = 80, endsOn = StoreClock.Today.AddDays(-1) });

        var updated = await _store.PutAsync($"/api/admin/products/{id}", StoreClient.ProductBody(price: 70));

        Assert.Equal(HttpStatusCode.BadRequest, blocked.StatusCode);
        Assert.Equal(JsonValueKind.Null, updated.GetProperty("offer").ValueKind);
    }

    [Fact]
    public async Task PublicApi_NeverExposesCostOrQuantities()
    {
        var id = await _store.CreateProductAsync(sizes: ["M"], cost: 40);
        await _store.CountAsync(id, ("M", 3));

        var slug = (await PublicProductAsync()).GetProperty("slug").GetString();
        foreach (var url in new[] { "/api/products", "/api/products/featured", $"/api/products/{slug}" })
        {
            var json = await _store.Http.GetStringAsync(url);
            Assert.DoesNotContain("\"cost\"", json);
            Assert.DoesNotContain("\"quantity\"", json);
        }
    }

    [Fact]
    public async Task SoldOutProducts_DisappearFromTheCatalog_AndReturnWithStock()
    {
        var id = await _store.CreateProductAsync(sizes: ["S", "M"]);
        await _store.CountAsync(id, ("S", 0), ("M", 0));

        Assert.Equal(0, (await _store.GetAsync("/api/products")).GetProperty("totalCount").GetInt32());
        Assert.Equal(0, (await _store.GetAsync("/api/products/featured")).GetArrayLength());
        Assert.False((await PublicProductAsync("?isAvailable=false")).GetProperty("isAvailable").GetBoolean());
        Assert.Equal(1, (await _store.GetAsync("/api/admin/products?stock=Agotado")).GetProperty("totalCount").GetInt32());

        await _store.CountAsync(id, ("M", 1));
        Assert.Equal("M", Assert.Single((await PublicProductAsync()).GetProperty("availableSizes").EnumerateArray().ToArray()).GetString());
    }

    [Fact]
    public async Task EditingAProduct_KeepsStockAndCost_WhenThePanelDoesNotSendThem()
    {
        var id = await _store.CreateProductAsync(sizes: ["S", "M"], cost: 40);
        await _store.CountAsync(id, ("S", 0), ("M", 3));

        var updated = await _store.PutAsync($"/api/admin/products/{id}", StoreClient.ProductBody(price: 120, sizes: ["S", "M", "L"]));

        Assert.Equal(40, updated.GetProperty("cost").GetDecimal());
        Assert.Equal(3, await _store.QuantityAsync(id, "M"));
        Assert.False(updated.GetProperty("sizes")[0].GetProperty("inStock").GetBoolean());
    }

    [Fact]
    public async Task RemovingASizeWithStock_IsRejected()
    {
        var id = await _store.CreateProductAsync(sizes: ["S", "M"]);
        await _store.CountAsync(id, ("M", 3));

        var response = await _store.Http.PutAsJsonAsync($"/api/admin/products/{id}", StoreClient.ProductBody(sizes: ["S"]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(3, await _store.QuantityAsync(id, "M"));
    }

    [Theory]
    [InlineData("""{"lines":[]}""")]
    [InlineData("""{"lines":null}""")]
    [InlineData("""{"lines":[null]}""")]
    [InlineData("""{"lines":[{"size":"M","quantity":-1}]}""")]
    [InlineData("""{"lines":[{"size":"M","quantity":100001}]}""")]
    [InlineData("""{"lines":[{"size":"XL","quantity":1}]}""")]
    [InlineData("""{"lines":[{"quantity":1}]}""")]
    [InlineData("""{"lines":[{"size":"m","quantity":1},{"size":"M ","quantity":2}]}""")]
    public async Task Count_RejectsInvalidLines(string json)
    {
        var id = await _store.CreateProductAsync(sizes: ["M"]);
        var response = await _store.Http.PutAsJsonAsync($"/api/admin/products/{id}/stock", JsonDocument.Parse(json).RootElement);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("entries", "Compra")]
    [InlineData("exits", "Danada")]
    public async Task EntriesAndExits_RequireAPreviousCount(string route, string reason)
    {
        var id = await _store.CreateProductAsync();
        var response = await _store.Http.PostAsJsonAsync($"/api/admin/products/{id}/stock/{route}", new { lines = new[] { new { quantity = 5 } }, reason });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("entries", """{"lines":[{"quantity":1}]}""")]                                    // sin motivo
    [InlineData("entries", """{"lines":[{"quantity":1}],"reason":"Danada"}""")]                  // motivo de salida
    [InlineData("entries", """{"lines":[{"quantity":1}],"reason":"Encontrada","unitCost":10}""")]
    [InlineData("entries", """{"lines":[{"quantity":1}],"reason":"Otro","note":"  "}""")]
    [InlineData("exits", """{"lines":[{"quantity":1}]}""")]
    [InlineData("exits", """{"lines":[{"quantity":1}],"reason":"Compra"}""")]
    [InlineData("exits", """{"lines":[{"quantity":1}],"reason":99}""")]
    [InlineData("exits", """{"lines":[{"quantity":1}],"reason":"Otro"}""")]
    [InlineData("exits", """{"lines":[{"quantity":0}],"reason":"Regalo"}""")]
    [InlineData("exits", """{"lines":[{"quantity":4}],"reason":"Regalo"}""")]                    // más de lo que hay
    public async Task EntriesAndExits_RejectInvalidData(string route, string json)
    {
        var id = await _store.CreateProductAsync();
        await _store.CountAsync(id, (null, 3));

        var response = await _store.Http.PostAsJsonAsync($"/api/admin/products/{id}/stock/{route}", JsonDocument.Parse(json).RootElement);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(3, await _store.QuantityAsync(id));
    }
}
