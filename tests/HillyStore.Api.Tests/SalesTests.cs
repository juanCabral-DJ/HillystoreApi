using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static HillyStore.Api.Tests.StoreClient;

namespace HillyStore.Api.Tests;

public sealed class SalesTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();
    private StoreClient _store = null!;

    public async Task InitializeAsync() => _store = await StoreClient.CreateAsync(_factory);

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private static object Cash(decimal amount) => new { amount, method = "Efectivo" };

    private static readonly object Ana = new { name = "Ana", phone = "+1 (829) 555-0001" };

    private static decimal Money(JsonElement sale, string property) => sale.GetProperty(property).GetDecimal();

    private async Task<HttpStatusCode> TrySellAsync(object body) => (await _store.Http.PostAsJsonAsync("/api/admin/sales", body)).StatusCode;

    private async Task<int> StampsAsync() =>
        (await _store.GetAsync("/api/admin/customers")).GetProperty("items")[0].GetProperty("stamps").GetInt32();

    // --- Flujos correctos ---

    [Fact]
    public async Task Sale_AppliesOfferAndDiscounts_ThenIsPaidInParts()
    {
        var blouse = await _store.CreateProductAsync(price: 1500, sizes: ["M"], cost: 700);
        await _store.CountAsync(blouse, ("M", 3));
        await _store.PutAsync($"/api/admin/products/{blouse}/offer", new { price = 1200 });

        // 2×1200 − 10 % = 2160; + Shein 1000 = 3160; − 160 = 3000
        var sale = await _store.SellAsync(new { customer = Ana, items = new[] { Item(blouse, "m", 2, discountPercentage: 10), Shein(1000) }, discountAmount = 160, payment = Cash(1500) });

        Assert.Equal(3160, Money(sale, "subtotal"));
        Assert.Equal(3000, Money(sale, "total"));
        Assert.Equal(1500, Money(sale, "balance"));
        Assert.Equal("Pendiente", sale.GetProperty("status").GetString());
        var line = sale.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("kind").GetString() == "Inventario");
        Assert.Equal((1500m, 1200m, 700m, 240m), (Money(line, "regularPrice"), Money(line, "unitPrice"), Money(line, "unitCost"), Money(line, "discountAmount")));
        Assert.Equal(1, await _store.QuantityAsync(blouse, "M"));

        var paid = await _store.PostAsync($"/api/admin/sales/{sale.GetProperty("id").GetInt32()}/payments", new { amount = 1500, method = "Transferencia" });
        Assert.Equal("Pagada", paid.GetProperty("status").GetString());
    }

    [Fact]
    public async Task LoyaltyCard_FillsUp_AndGivesADiscount()
    {
        await _store.EnableLoyaltyAsync(stampsRequired: 2, rewardPercentage: 20);
        for (var i = 0; i < 2; i++)
        {
            await _store.SellAsync(new { customer = Ana, items = new[] { Shein(500) }, payment = Cash(500) });
        }

        Assert.True((await _store.GetAsync("/api/admin/customers")).GetProperty("items")[0].GetProperty("rewardAvailable").GetBoolean());
        var sale = await _store.SellAsync(new { customer = Ana, items = new[] { Shein(1000) }, redeemReward = true, payment = Cash(800) });

        Assert.Equal(200, Money(sale, "discountAmount"));
        Assert.Equal("Pagada", sale.GetProperty("status").GetString());
        Assert.Equal(1, await StampsAsync()); // gastó 2 y ganó 1 con esta compra
    }

    // --- Errores y extremos: venta ---

    [Fact]
    public async Task Sale_RejectsMoreThanAvailable_EvenSplitInTwoLines()
    {
        var id = await _store.CreateProductAsync();
        await _store.CountAsync(id, (null, 3));

        Assert.Equal(HttpStatusCode.BadRequest, await TrySellAsync(new { items = new[] { Item(id, quantity: 2), Item(id, quantity: 2) }, payment = Cash(400) }));
        Assert.Equal(3, await _store.QuantityAsync(id));
    }

    [Fact]
    public async Task UncountedProduct_CanBeSold_WithoutInventingStock()
    {
        var id = await _store.CreateProductAsync();
        var sale = await _store.SellAsync(new { items = new[] { Item(id) }, payment = Cash(100) });
        await _store.PostAsync($"/api/admin/sales/{sale.GetProperty("id").GetInt32()}/cancel", new { reason = "Error", refundPayments = true, refundMethod = "Efectivo" });

        var product = await _store.GetAsync($"/api/admin/products/{id}");
        Assert.Equal(JsonValueKind.Null, product.GetProperty("quantity").ValueKind);
    }

    public static TheoryData<string> InvalidSales => new()
    {
        """{"items":null}""",
        """{"items":[]}""",
        """{"items":[null]}""",
        """{"items":[{"kind":"Inventario","quantity":1}]}""",
        """{"items":[{"kind":"Inventario","productId":999,"quantity":1}]}""",
        """{"items":[{"kind":"Inventario","productId":1,"quantity":0}]}""",
        """{"items":[{"kind":"Inventario","productId":1,"quantity":1,"unitPrice":1}],"payment":{"amount":1,"method":"Efectivo"}}""",
        """{"items":[{"kind":"Inventario","productId":1,"quantity":1}]}""",                                                               // saldo sin cliente
        """{"items":[{"kind":"Inventario","productId":1,"quantity":1}],"payment":{"amount":100.01,"method":"Efectivo"}}""",                // cobra de más
        """{"items":[{"kind":"Inventario","productId":1,"quantity":1}],"payment":{"amount":-5,"method":"Efectivo"}}""",
        """{"items":[{"kind":"Inventario","productId":1,"quantity":1}],"payment":{"amount":100,"method":7}}""",
        """{"items":[{"kind":"Inventario","productId":1,"quantity":1,"discountAmount":100.01}]}""",
        """{"items":[{"kind":"Inventario","productId":1,"quantity":1,"discountPercentage":101}]}""",
        """{"items":[{"kind":"Inventario","productId":1,"quantity":1,"discountPercentage":10,"discountAmount":10}]}""",
        """{"items":[{"kind":"Inventario","productId":1,"quantity":1}],"discountAmount":-1}""",
        """{"items":[{"kind":"Shein","quantity":1,"unitPrice":100}]}""",
        """{"items":[{"kind":"Shein","quantity":1,"description":"x"}]}""",
        """{"items":[{"kind":"Shein","quantity":1000,"description":"x","unitPrice":99999999.99}],"customer":{"name":"Ana"}}""",
        """{"items":[{"kind":"Shein","quantity":1,"description":"x","unitPrice":10}],"customer":{"name":"Ana","phone":"123"}}""",
        """{"items":[{"kind":"Shein","quantity":1,"description":"x","unitPrice":10}],"customerId":999}""",
        """{"items":[{"kind":"Shein","quantity":1,"description":"x","unitPrice":10}],"customer":{"name":"Ana"},"soldAt":"2999-01-01T00:00:00Z"}""",
        """{"items":[{"kind":"Shein","quantity":1,"description":"x","unitPrice":10}],"customer":{"name":"Ana"},"redeemReward":true}"""
    };

    [Theory]
    [MemberData(nameof(InvalidSales))]
    public async Task Sale_RejectsInvalidData(string json)
    {
        await _store.CreateProductAsync();
        await _store.EnableLoyaltyAsync();

        Assert.Equal(HttpStatusCode.BadRequest, await TrySellAsync(JsonDocument.Parse(json).RootElement));
        Assert.Equal(0, (await _store.GetAsync("/api/admin/sales")).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task RepeatedRequest_DoesNotDuplicateSaleOrPayment()
    {
        var id = await _store.CreateProductAsync();
        await _store.CountAsync(id, (null, 5));
        var body = new { requestId = Guid.NewGuid(), customer = Ana, items = new[] { Item(id) } };
        var first = await _store.SellAsync(body);
        var second = await _store.SellAsync(body);
        var saleId = first.GetProperty("id").GetInt32();
        var payment = new { amount = 40, method = "Efectivo", requestId = Guid.NewGuid() };
        await _store.PostAsync($"/api/admin/sales/{saleId}/payments", payment);
        var paid = await _store.PostAsync($"/api/admin/sales/{saleId}/payments", payment);

        Assert.Equal(saleId, second.GetProperty("id").GetInt32());
        Assert.Equal(4, await _store.QuantityAsync(id));
        Assert.Equal(40, Money(paid, "paidAmount"));
    }

    [Fact]
    public async Task DeletingAProduct_KeepsItsSales_AndTheyCanStillBeCancelled()
    {
        var id = await _store.CreateProductAsync();
        await _store.CountAsync(id, (null, 1));
        var sale = await _store.SellAsync(new { items = new[] { Item(id) }, payment = Cash(100) });
        Assert.Equal(HttpStatusCode.NoContent, (await _store.Http.DeleteAsync($"/api/admin/products/{id}")).StatusCode);

        var url = $"/api/admin/sales/{sale.GetProperty("id").GetInt32()}";
        Assert.Equal("Blusa", (await _store.GetAsync(url)).GetProperty("items")[0].GetProperty("description").GetString());
        await _store.PostAsync($"{url}/cancel", new { reason = "Error", refundPayments = false });
    }

    [Fact]
    public async Task SamePhone_ReusesTheCustomer()
    {
        await _store.SellAsync(new { customer = Ana, items = new[] { Shein(100) } });
        await _store.SellAsync(new { customer = new { name = "Ana María", phone = "8295550001" }, items = new[] { Shein(50) } });

        var customer = Assert.Single((await _store.GetAsync("/api/admin/customers")).GetProperty("items").EnumerateArray().ToArray());
        Assert.Equal(150, Money(customer, "balance"));
        Assert.Equal(HttpStatusCode.BadRequest, (await _store.Http.PostAsJsonAsync("/api/admin/customers", Ana)).StatusCode);
    }

    [Fact]
    public async Task Customers_FilterByDebt_OldestFirst()
    {
        async Task SellAsync(string name, int daysAgo, decimal paid) => await _store.SellAsync(new
        {
            customer = new { name, phone = $"829555{daysAgo:0000}" }, items = new[] { Shein(100) }, payment = Cash(paid), soldAt = DateTimeOffset.UtcNow.AddDays(-daysAgo)
        });
        await SellAsync("Ana", 5, 40);
        await SellAsync("Luz", 70, 90);
        await SellAsync("Eva", 90, 100);

        var debtors = (await _store.GetAsync("/api/admin/customers?filter=Deben")).GetProperty("items").EnumerateArray().ToArray();
        var summary = await _store.GetAsync("/api/admin/customers/summary");
        var paid = (await _store.GetAsync("/api/admin/customers?search=eva")).GetProperty("items")[0];

        Assert.Equal(["Luz", "Ana"], debtors.Select(c => c.GetProperty("name").GetString()));
        Assert.Equal(DateTime.UtcNow.AddDays(-70), debtors[0].GetProperty("oldestDebtAt").GetDateTime(), TimeSpan.FromMinutes(5));
        Assert.Equal(JsonValueKind.Null, paid.GetProperty("oldestDebtAt").ValueKind);
        Assert.Equal((70m, 2, 10m, 1), (Money(summary, "totalBalance"), summary.GetProperty("debtors").GetInt32(), Money(summary, "overdueBalance"), summary.GetProperty("overdueDebtors").GetInt32()));
        Assert.Equal("8295550005", (await _store.GetAsync("/api/admin/sales?search=ana")).GetProperty("items")[0].GetProperty("customerPhone").GetString());
    }

    [Fact]
    public async Task Customers_FilterByCompletedCard_OnlyWhileLoyaltyIsOn()
    {
        const string url = "/api/admin/customers?filter=TarjetaCompleta";
        await _store.EnableLoyaltyAsync(stampsRequired: 2);
        await _store.SellAsync(new { customer = Ana, items = new[] { Shein(50) }, payment = Cash(50) });
        Assert.Equal(0, (await _store.GetAsync(url)).GetProperty("totalCount").GetInt32());

        await _store.SellAsync(new { customer = Ana, items = new[] { Shein(50) }, payment = Cash(50) });
        Assert.Equal(1, (await _store.GetAsync(url)).GetProperty("totalCount").GetInt32());
        Assert.Equal(1, (await _store.GetAsync("/api/admin/customers/summary")).GetProperty("completedCards").GetInt32());

        await _store.PutAsync("/api/admin/loyalty/settings", new { enabled = false, stampsRequired = 2, minPurchase = 0, rewardPercentage = 20 });
        Assert.Equal(0, (await _store.GetAsync(url)).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Customers_IgnoreCancelledDebts_AndRejectUnknownFilters()
    {
        var sale = await _store.SellAsync(new { customer = Ana, items = new[] { Shein(100) } });
        await _store.PostAsync($"/api/admin/sales/{sale.GetProperty("id").GetInt32()}/cancel", new { reason = "Error" });
        await _store.SellAsync(new { items = new[] { Shein(100) }, payment = Cash(100) }); // sin cliente

        Assert.Equal(0, (await _store.GetAsync("/api/admin/customers?filter=Deben")).GetProperty("totalCount").GetInt32());
        Assert.Equal(0, Money(await _store.GetAsync("/api/admin/customers/summary"), "totalBalance"));
        Assert.Equal(HttpStatusCode.BadRequest, (await _store.Http.GetAsync("/api/admin/customers?filter=Otro")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("/api/admin/customers/summary")).StatusCode);
    }

    // --- Errores y extremos: anulaciones ---

    [Fact]
    public async Task Cancel_ReturnsStockAndStamps_AndCannotBeRepeated()
    {
        await _store.EnableLoyaltyAsync();
        var id = await _store.CreateProductAsync(sizes: ["M"]);
        await _store.CountAsync(id, ("M", 1));
        var sale = await _store.SellAsync(new { customer = Ana, items = new[] { Item(id, "M") }, payment = Cash(100) });
        var url = $"/api/admin/sales/{sale.GetProperty("id").GetInt32()}/cancel";
        Assert.Equal(1, await StampsAsync());

        var undecided = await _store.Http.PostAsJsonAsync(url, new { reason = "Error" });
        var cancelled = await _store.PostAsync(url, new { reason = "Error", refundPayments = true, refundMethod = "Efectivo" });
        var repeated = await _store.Http.PostAsJsonAsync(url, new { reason = "Error", refundPayments = true, refundMethod = "Efectivo" });

        Assert.Equal(HttpStatusCode.BadRequest, undecided.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, repeated.StatusCode);
        Assert.Equal(100, Money(cancelled, "refundedAmount"));
        Assert.Equal(0, Money(cancelled, "balance"));
        Assert.Equal(1, await _store.QuantityAsync(id, "M"));
        Assert.Equal(0, await StampsAsync());
    }

    [Fact]
    public async Task CancellingARedeemedSale_GivesTheCardBack()
    {
        await _store.EnableLoyaltyAsync(stampsRequired: 1);
        await _store.SellAsync(new { customer = Ana, items = new[] { Shein(100) }, payment = Cash(100) });
        var sale = await _store.SellAsync(new { customer = Ana, items = new[] { Shein(100) }, redeemReward = true });
        Assert.Equal(0, await StampsAsync());

        await _store.PostAsync($"/api/admin/sales/{sale.GetProperty("id").GetInt32()}/cancel", new { reason = "Error" });

        Assert.Equal(1, await StampsAsync());
    }

    [Fact]
    public async Task VoidingAPayment_ReopensTheDebt_AndRemovesTheStamp()
    {
        await _store.EnableLoyaltyAsync();
        var sale = await _store.SellAsync(new { customer = Ana, items = new[] { Shein(100) }, payment = Cash(100) });
        var url = $"/api/admin/sales/{sale.GetProperty("id").GetInt32()}/payments/{sale.GetProperty("payments")[0].GetProperty("id").GetInt32()}/void";

        var voided = await _store.PostAsync(url, new { reason = "Monto equivocado" });

        Assert.Equal(100, Money(voided, "balance"));
        Assert.Equal(0, await StampsAsync());
        Assert.Equal(100, Money(await _store.GetAsync("/api/admin/receivables"), "totalBalance"));
        Assert.Equal(HttpStatusCode.BadRequest, (await _store.Http.PostAsJsonAsync(url, new { reason = "Otra vez" })).StatusCode);
    }

    [Fact]
    public async Task Loyalty_IgnoresSmallOrUnpaidSales()
    {
        await _store.EnableLoyaltyAsync(minPurchase: 500);
        await _store.SellAsync(new { customer = Ana, items = new[] { Shein(499.99m) }, payment = Cash(499.99m) });
        await _store.SellAsync(new { customer = Ana, items = new[] { Shein(500) }, payment = Cash(499) });

        Assert.Equal(0, await StampsAsync());
    }

    [Theory]
    [InlineData("/api/admin/sales")]
    [InlineData("/api/admin/receivables")]
    [InlineData("/api/admin/customers")]
    [InlineData("/api/admin/loyalty/settings")]
    [InlineData("/api/admin/products/1/stock/movements")]
    public async Task FinancialData_RequiresLogin(string url)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync(url)).StatusCode);
    }
}
