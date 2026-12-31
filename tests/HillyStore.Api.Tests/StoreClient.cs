using System.Net.Http.Json;
using System.Text.Json;

namespace HillyStore.Api.Tests;

/// <summary>Atajos del panel para las pruebas. Fallan si la API no responde con éxito.</summary>
public sealed class StoreClient(HttpClient http)
{
    public HttpClient Http => http;

    public static async Task<StoreClient> CreateAsync(ApiFactory factory)
    {
        var client = factory.CreateClient();
        await ApiFactory.AuthenticateAsync(client);
        return new StoreClient(client);
    }

    public static object Item(int productId, string? size = null, int quantity = 1, decimal? discountPercentage = null, decimal? discountAmount = null) =>
        new { kind = "Inventario", productId, size, quantity, discountPercentage, discountAmount };

    public static object Shein(decimal unitPrice, int quantity = 1) =>
        new { kind = "Shein", description = "Vestido de Shein", unitPrice, quantity };

    public static object ProductBody(decimal price = 100, string[]? sizes = null, decimal? cost = null) => new
    {
        name = "Blusa", price, cost, audience = "Mujeres", categoryId = 1, isAvailable = true, isFeatured = true,
        sizes = sizes?.Select(label => new { label, inStock = true })
    };

    public Task<JsonElement> GetAsync(string url) => ReadAsync(http.GetAsync(url));

    public Task<JsonElement> PostAsync(string url, object body) => ReadAsync(http.PostAsJsonAsync(url, body));

    public Task<JsonElement> PutAsync(string url, object body) => ReadAsync(http.PutAsJsonAsync(url, body));

    public Task<JsonElement> SellAsync(object body) => PostAsync("/api/admin/sales", body);

    public async Task<int> CreateProductAsync(decimal price = 100, string[]? sizes = null, decimal? cost = null) =>
        (await PostAsync("/api/admin/products", ProductBody(price, sizes, cost))).GetProperty("id").GetInt32();

    public Task CountAsync(int productId, params (string? Size, int Quantity)[] lines) =>
        PutAsync($"/api/admin/products/{productId}/stock", new { lines = lines.Select(l => new { size = l.Size, quantity = l.Quantity }) });

    public async Task<int> QuantityAsync(int productId, string? size = null)
    {
        var product = await GetAsync($"/api/admin/products/{productId}");
        var holder = size is null ? product : product.GetProperty("sizes").EnumerateArray().Single(s => s.GetProperty("label").GetString() == size);
        return holder.GetProperty("quantity").GetInt32();
    }

    public Task EnableLoyaltyAsync(int stampsRequired = 2, decimal minPurchase = 0, int rewardPercentage = 20) =>
        PutAsync("/api/admin/loyalty/settings", new { enabled = true, stampsRequired, minPurchase, rewardPercentage });

    private static async Task<JsonElement> ReadAsync(Task<HttpResponseMessage> pending)
    {
        using var response = await pending;
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {text}");
        return JsonDocument.Parse(text).RootElement;
    }
}
