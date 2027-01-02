using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using HillyStore.Application.Common.Text;
using HillyStore.Domain.Entities;
using HillyStore.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace HillyStore.Api.Tests;

public sealed class StorefrontTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _client = _factory.CreateClient();
        await ApiFactory.AuthenticateAsync(_client);
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private static object ProductBody(string name = "Vestido", string? slug = null, decimal price = 100, int categoryId = 1, object? sizes = null) =>
        new { name, slug, price, audience = "Mujeres", categoryId, isAvailable = true, isFeatured = true, sizes };

    private static object CategoryBody(bool isActive = true, string? imageUrl = null, object? audience = null) =>
        new { name = "Vestidos", slug = "vestidos", usesSizes = true, sortOrder = 1, isActive, imageUrl, audience };

    private async Task<JsonElement> CreateProductAsync(string name = "Vestido")
    {
        var response = await _client.PostAsJsonAsync("/api/admin/products", ProductBody(name));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        using var scope = _factory.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private Task<int[]> AddImagesAsync(int productId) => WithDbAsync(async db =>
    {
        var images = new[]
        {
            new ProductImage { ProductId = productId, Url = "/uploads/products/test-a.webp", SortOrder = 1, IsPrimary = true },
            new ProductImage { ProductId = productId, Url = "/uploads/products/test-b.webp", SortOrder = 2 }
        };
        db.ProductImages.AddRange(images);
        await db.SaveChangesAsync();
        return images.Select(i => i.Id).ToArray();
    });

    private async Task<Dictionary<string, int>> CategoryCountsAsync(string query = "") =>
        (await _client.GetFromJsonAsync<JsonElement>($"/api/categories{query}")).EnumerateArray()
            .ToDictionary(c => c.GetProperty("slug").GetString()!, c => c.GetProperty("productCount").GetInt32());

    // --- Flujos correctos ---

    [Fact]
    public async Task Categories_CountProducts_ForEachAudience()
    {
        await CreateProductAsync();
        await _client.PostAsJsonAsync("/api/admin/products", new { name = "Camisa", price = 100, audience = "Hombres", categoryId = 2, isAvailable = true, isFeatured = false });

        var (all, men) = (await CategoryCountsAsync(), await CategoryCountsAsync("?audience=Hombres"));

        Assert.Equal((1, 1), (all["vestidos"], all["camisas"]));
        Assert.Equal(1, men["camisas"]);
        Assert.DoesNotContain("vestidos", men.Keys); // es solo de mujeres
    }

    [Fact]
    public async Task Catalog_ShowsThePrimaryImage()
    {
        var id = (await CreateProductAsync()).GetProperty("id").GetInt32();
        var images = await AddImagesAsync(id);
        await _client.PatchAsync($"/api/admin/products/{id}/images/{images[1]}/primary", null);

        var list = await _client.GetFromJsonAsync<JsonElement>("/api/products");
        var featured = await _client.GetFromJsonAsync<JsonElement>("/api/products/featured");

        Assert.Equal("/uploads/products/test-b.webp", list.GetProperty("items")[0].GetProperty("primaryImageUrl").GetString());
        Assert.Equal("/uploads/products/test-b.webp", featured[0].GetProperty("primaryImageUrl").GetString());
    }

    [Fact]
    public async Task UpdateCategory_KeepsImage_WhenOmitted_AndClearsIt_WhenEmpty()
    {
        await _client.PutAsJsonAsync("/api/admin/categories/1", CategoryBody(imageUrl: "/uploads/products/c.webp"));

        var kept = await (await _client.PutAsJsonAsync("/api/admin/categories/1", CategoryBody())).Content.ReadFromJsonAsync<JsonElement>();
        var cleared = await (await _client.PutAsJsonAsync("/api/admin/categories/1", CategoryBody(imageUrl: ""))).Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("/uploads/products/c.webp", kept.GetProperty("imageUrl").GetString());
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("imageUrl").ValueKind);
    }

    // --- Errores y extremos ---

    [Fact]
    public async Task UpdateCategory_SavesAudience_AndClearsIt_WhenNull()
    {
        await _client.PutAsJsonAsync("/api/admin/categories/1", CategoryBody(audience: "Hombres"));
        var saved = await _client.GetFromJsonAsync<JsonElement>("/api/categories");
        await _client.PutAsJsonAsync("/api/admin/categories/1", CategoryBody());
        var cleared = await _client.GetFromJsonAsync<JsonElement>("/api/admin/categories");

        Assert.Equal("Hombres", saved[0].GetProperty("audience").GetString());
        Assert.Equal(JsonValueKind.Null, cleared[0].GetProperty("audience").ValueKind);
    }

    [Theory]
    [InlineData("Ninos")]
    [InlineData(99)]
    public async Task UpdateCategory_RejectsUnknownAudience(object audience)
    {
        var response = await _client.PutAsJsonAsync("/api/admin/categories/1", CategoryBody(audience: audience));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DeletingPrimaryImage_PromotesTheNextOne()
    {
        var product = await CreateProductAsync();
        var id = product.GetProperty("id").GetInt32();
        var images = await AddImagesAsync(id);

        await _client.DeleteAsync($"/api/admin/products/{id}/images/{images[0]}");

        var detail = await _client.GetFromJsonAsync<JsonElement>($"/api/products/{product.GetProperty("slug").GetString()}");
        var remaining = Assert.Single(detail.GetProperty("images").EnumerateArray().ToArray());
        Assert.True(remaining.GetProperty("isPrimary").GetBoolean());
    }

    [Fact]
    public async Task Categories_DoNotCountWhatCannotBeBought()
    {
        var soldOut = (await CreateProductAsync()).GetProperty("id").GetInt32();
        var hidden = (await CreateProductAsync("Otro")).GetProperty("id").GetInt32();
        await _client.PutAsJsonAsync($"/api/admin/products/{soldOut}/stock", new { lines = new[] { new { quantity = 0 } } });
        await _client.PatchAsJsonAsync($"/api/admin/products/{hidden}/availability", new { isAvailable = false });

        Assert.Equal(0, (await CategoryCountsAsync())["vestidos"]);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync("/api/categories?audience=Ninos")).StatusCode);
    }

    [Fact]
    public async Task InactiveCategory_HidesItsProducts()
    {
        await CreateProductAsync();
        await _client.PutAsJsonAsync("/api/admin/categories/1", CategoryBody(isActive: false));

        Assert.Equal(0, (await _client.GetFromJsonAsync<JsonElement>("/api/products")).GetProperty("totalCount").GetInt32());
        Assert.Equal(0, (await _client.GetFromJsonAsync<JsonElement>("/api/products/featured")).GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/products/vestido")).StatusCode);
        Assert.Equal(1, (await _client.GetFromJsonAsync<JsonElement>("/api/admin/products")).GetProperty("totalCount").GetInt32());
    }

    public static TheoryData<object> InvalidProducts => new()
    {
        ProductBody(categoryId: 9999),
        ProductBody(price: 100_000_000m),
        ProductBody(price: 0),
        ProductBody(slug: new string('a', 181)),
        ProductBody(sizes: new[] { new { label = "m", inStock = true }, new { label = "M ", inStock = true } }),
        ProductBody(sizes: new object?[] { null })
    };

    [Theory]
    [MemberData(nameof(InvalidProducts))]
    public async Task CreateProduct_ReturnsBadRequest_ForInvalidData(object body)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync("/api/admin/products", body)).StatusCode);
    }

    [Fact]
    public async Task UpdateProduct_RejectsSlugOfAnotherProduct()
    {
        await CreateProductAsync("Uno");
        var second = await CreateProductAsync("Dos");

        var response = await _client.PutAsJsonAsync($"/api/admin/products/{second.GetProperty("id").GetInt32()}", ProductBody("Dos", "uno"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("javascript:alert(1)")]
    [InlineData("instagram.com/hillystore")]
    public async Task UpdateSettings_RejectsInvalidInstagram(string? instagramUrl)
    {
        var response = await _client.PutAsJsonAsync("/api/admin/settings", new
        {
            whatsAppNumber = "8295551234", address = "Baní", opensAt = "09:00", closesAt = "17:00",
            instagramUrl, depositPercentage = 50, sheinMinDays = 15, sheinMaxDays = 20
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task MalformedRequests_ReturnApiError()
    {
        var badJson = await _client.PostAsync("/api/admin/faqs", new StringContent("{bad", Encoding.UTF8, "application/json"));
        var badFilter = await _client.GetAsync("/api/products?audience=zzz");

        foreach (var response in new[] { badJson, badFilter })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("BAD_REQUEST", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        }
    }

    [Theory]
    [InlineData("Pantalón Baní Niña", "pantalon-bani-nina")]
    [InlineData("  Tops & Blusas -- 2026 ", "tops-blusas-2026")]
    [InlineData("👗", "x")]
    [InlineData("", "x")]
    public void Slug_KeepsAccentedLetters(string input, string expected)
    {
        Assert.Equal(expected, SlugGenerator.Generate(input, "x"));
    }
}
