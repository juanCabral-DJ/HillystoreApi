using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HillyStore.Application.Common;
using HillyStore.Application.Finance;
using HillyStore.Domain.Entities;
using HillyStore.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using static HillyStore.Api.Tests.StoreClient;

namespace HillyStore.Api.Tests;

public sealed class FinanceTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();
    private StoreClient _store = null!;

    public async Task InitializeAsync() => _store = await StoreClient.CreateAsync(_factory);

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private static object Cash(decimal amount) => new { amount, method = "Efectivo" };

    private static readonly object Ana = new { name = "Ana" };

    private static decimal Amount(JsonElement json, string property) => json.GetProperty(property).GetDecimal();

    private static int Id(JsonElement json) => json.GetProperty("id").GetInt32();

    private async Task<JsonElement> FiguresAsync(string period = "current") => (await _store.GetAsync("/api/admin/finance/summary")).GetProperty(period);

    private async Task<int> StockedProductAsync(decimal price = 100, decimal? cost = 40, int quantity = 10)
    {
        var id = await _store.CreateProductAsync(price, cost: cost);
        await _store.CountAsync(id, (null, quantity));
        return id;
    }

    private static object Return(JsonElement sale, int quantity, bool isDamaged = false, string? refundMethod = "Efectivo", int item = 0) => new
    {
        items = new[] { new { saleItemId = Id(sale.GetProperty("items")[item]), quantity, isDamaged } }, reason = "No le sirvió", refundMethod
    };

    private Task<JsonElement> ReturnAsync(JsonElement sale, int quantity, bool isDamaged = false) =>
        _store.PostAsync($"/api/admin/sales/{Id(sale)}/returns", Return(sale, quantity, isDamaged));

    // --- Flujos correctos ---

    [Fact]
    public async Task Summary_AddsUpSalesCostsExpensesAndLosses()
    {
        var id = await StockedProductAsync(price: 100, cost: 40);
        await _store.PutAsync($"/api/admin/products/{id}/offer", new { price = 90 });
        await _store.SellAsync(new { customer = Ana, items = new[] { Item(id, quantity: 4, discountAmount: 60) }, discountPercentage = 10, payment = Cash(200) });
        await _store.PostAsync($"/api/admin/products/{id}/stock/exits", new { lines = new[] { new { quantity = 1 } }, reason = "Perdida" });
        await _store.PostAsync($"/api/admin/products/{id}/stock/exits", new { lines = new[] { new { quantity = 1 } }, reason = "DevolucionProveedor" });
        await _store.PostAsync("/api/admin/expenses", new { amount = 25.5, category = "Transporte", method = "Transferencia" });

        var figures = await FiguresAsync();

        // 4×90 − 60 = 300; −10 % = 270
        Assert.Equal(270, Amount(figures, "sold"));
        Assert.Equal(200, Amount(figures, "collectedCash"));
        Assert.Equal(160, Amount(figures, "costOfSales"));
        Assert.Equal(40, Amount(figures, "stockLosses"));
        Assert.Equal(-40, Amount(figures, "stockPurchases")); // solo hubo una devolución al proveedor
        Assert.Equal(270 - 160 - 40 - 25.5m, Amount(figures, "netProfit"));
        Assert.True(figures.GetProperty("profitIsComplete").GetBoolean());
        var discounts = figures.GetProperty("discounts");
        Assert.Equal((40m, 60m, 30m, 0m), (Amount(discounts, "offers"), Amount(discounts, "items"), Amount(discounts, "orders"), Amount(discounts, "loyalty")));
        Assert.Equal(70, Amount((await _store.GetAsync("/api/admin/finance/summary")).GetProperty("receivables"), "upTo15Days"));
    }

    [Fact]
    public async Task PartialReturn_RestocksRefundsAndLowersTheSale()
    {
        var id = await StockedProductAsync();
        var sale = await _store.SellAsync(new { items = new[] { Item(id, quantity: 3) }, discountPercentage = 10, payment = Cash(270) });

        var returned = await ReturnAsync(sale, 1);
        var figures = await FiguresAsync();

        Assert.Equal((180m, 180m, 90m), (Amount(returned, "total"), Amount(returned, "paidAmount"), Amount(returned, "refundedAmount")));
        Assert.Equal("Pagada", returned.GetProperty("status").GetString());
        Assert.Equal(8, await _store.QuantityAsync(id));
        Assert.Equal((180m, 180m, 80m), (Amount(figures, "sold"), Amount(figures, "collected"), Amount(figures, "costOfSales")));
    }

    // --- Errores y extremos: devoluciones ---

    [Fact]
    public async Task Return_ReducesTheDebtFirst_WithoutRefundingMoney()
    {
        var id = await StockedProductAsync();
        var sale = await _store.SellAsync(new { customer = Ana, items = new[] { Item(id, quantity: 3) }, payment = Cash(50) });

        var returned = await _store.PostAsync($"/api/admin/sales/{Id(sale)}/returns", Return(sale, 1, refundMethod: null));

        Assert.Equal((150m, 0m), (Amount(returned, "balance"), Amount(returned, "refundedAmount")));
    }

    [Fact]
    public async Task DamagedReturn_CountsAsLoss_NotAsStock()
    {
        var id = await StockedProductAsync();
        var sale = await _store.SellAsync(new { items = new[] { Item(id, quantity: 2) }, payment = Cash(200) });

        await ReturnAsync(sale, 1, isDamaged: true);
        var figures = await FiguresAsync();

        Assert.Equal(8, await _store.QuantityAsync(id));
        Assert.Equal((40m, 40m, 20m), (Amount(figures, "costOfSales"), Amount(figures, "stockLosses"), Amount(figures, "netProfit")));
    }

    [Fact]
    public async Task ReturningInParts_NeverLosesCents()
    {
        var id = await StockedProductAsync(price: 33.33m);
        var sale = await _store.SellAsync(new { items = new[] { Item(id, quantity: 3), Shein(0.01m) }, discountAmount = 10, payment = Cash(90) });

        await ReturnAsync(sale, 1);
        await ReturnAsync(sale, 1);
        var last = await ReturnAsync(sale, 1);

        Assert.Equal(90, Amount(last, "returnedAmount") + Amount(last, "total"));
        Assert.InRange(Amount(last, "total"), 0, 0.01m);
        Assert.Equal(0, Amount(last, "balance"));
    }

    [Fact]
    public async Task Return_RejectsInvalidRequests()
    {
        var id = await StockedProductAsync();
        var sale = await _store.SellAsync(new { items = new[] { Item(id, quantity: 2) }, payment = Cash(200) });
        var url = $"/api/admin/sales/{Id(sale)}/returns";
        var invalid = new[]
        {
            Return(sale, 3), Return(sale, 0), Return(sale, -1),
            Return(sale, 2),                       // toda la venta: debe anularse
            Return(sale, 1, refundMethod: null),   // hay que devolver dinero y no dice cómo
            new { items = new[] { new { saleItemId = 9999, quantity = 1 } }, reason = "x", refundMethod = "Efectivo" },
            new { items = Array.Empty<object>(), reason = "x" },
            new { items = (object?)null, reason = "x" }
        };

        foreach (var body in invalid)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await _store.Http.PostAsJsonAsync(url, body)).StatusCode);
        }

        Assert.Equal(8, await _store.QuantityAsync(id));
        Assert.Equal(200, Amount(await _store.GetAsync($"/api/admin/sales/{Id(sale)}"), "total"));
    }

    [Fact]
    public async Task CancellingAfterAReturn_OnlyReturnsWhatWasLeft()
    {
        var id = await StockedProductAsync();
        var sale = await _store.SellAsync(new { items = new[] { Item(id, quantity: 3) }, payment = Cash(300) });
        await ReturnAsync(sale, 1);

        var cancelled = await _store.PostAsync($"/api/admin/sales/{Id(sale)}/cancel", new { reason = "Error", refundPayments = true, refundMethod = "Efectivo" });
        var figures = await FiguresAsync();

        Assert.Equal(10, await _store.QuantityAsync(id));
        Assert.Equal(300, Amount(cancelled, "refundedAmount"));
        Assert.Equal((0m, 0m, 0m), (Amount(figures, "sold"), Amount(figures, "collected"), Amount(figures, "netProfit")));
        Assert.Equal(HttpStatusCode.BadRequest, (await _store.Http.PostAsJsonAsync($"/api/admin/sales/{Id(sale)}/returns", Return(sale, 1))).StatusCode);
    }

    [Fact]
    public async Task ReturnBelowTheLoyaltyMinimum_RemovesTheStamp()
    {
        await _store.EnableLoyaltyAsync(minPurchase: 200);
        var id = await StockedProductAsync();
        var sale = await _store.SellAsync(new { customer = Ana, items = new[] { Item(id, quantity: 2) }, payment = Cash(200) });

        var returned = await ReturnAsync(sale, 1);

        Assert.Equal(1, sale.GetProperty("stampsEarned").GetInt32());
        Assert.Equal(0, returned.GetProperty("stampsEarned").GetInt32());
    }

    [Fact]
    public async Task PaymentAlreadyRefunded_CannotBeVoided()
    {
        var id = await StockedProductAsync();
        var sale = await _store.SellAsync(new { customer = Ana, items = new[] { Item(id, quantity: 2) }, payment = Cash(200) });
        await ReturnAsync(sale, 1);

        var response = await _store.Http.PostAsJsonAsync($"/api/admin/sales/{Id(sale)}/payments/{Id(sale.GetProperty("payments")[0])}/void", new { reason = "x" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // --- Errores y extremos: resumen ---

    [Fact]
    public async Task RetainedDeposit_IsIncome_AndNotASale()
    {
        var sale = await _store.SellAsync(new { customer = Ana, items = new[] { Shein(100) }, payment = Cash(50) });
        await _store.PostAsync($"/api/admin/sales/{Id(sale)}/cancel", new { reason = "No la retiró", refundPayments = false });

        var figures = await FiguresAsync();

        Assert.Equal((0m, 50m, 50m, 50m), (Amount(figures, "sold"), Amount(figures, "retainedDeposits"), Amount(figures, "netProfit"), Amount(figures, "collected")));
    }

    [Fact]
    public async Task MissingCosts_AreReported_AndCanBeCompleted()
    {
        var id = await StockedProductAsync(cost: null);
        var first = await _store.SellAsync(new { items = new[] { Item(id, quantity: 2) }, payment = Cash(200) });
        await _store.SellAsync(new { items = new[] { Item(id) }, payment = Cash(100) });

        var before = await FiguresAsync();
        Assert.False(before.GetProperty("profitIsComplete").GetBoolean());
        Assert.Equal((2m, 3m, 300m), (Amount(before.GetProperty("missingCost"), "sales"), Amount(before.GetProperty("missingCost"), "units"), Amount(before.GetProperty("missingCost"), "revenue")));
        Assert.Equal(JsonValueKind.Null, (await _store.GetAsync("/api/admin/finance/top-products"))[0].GetProperty("profit").ValueKind);

        await _store.PutAsync($"/api/admin/sales/{Id(first)}/items/{Id(first.GetProperty("items")[0])}/cost", new { unitCost = 40, applyToProduct = true });

        var after = await FiguresAsync();
        Assert.True(after.GetProperty("profitIsComplete").GetBoolean());
        Assert.Equal(180, Amount(after, "grossProfit"));
    }

    [Fact]
    public async Task EmptyStore_ReturnsZerosAndAFullSeries()
    {
        var from = StoreClock.Today.AddDays(-9);
        var summary = await _store.GetAsync($"/api/admin/finance/summary?from={from:yyyy-MM-dd}");

        Assert.Equal(10, summary.GetProperty("series").GetArrayLength());
        Assert.Equal(0, Amount(summary.GetProperty("current"), "netProfit"));
        Assert.Equal(0, (await _store.GetAsync("/api/admin/finance/top-products?count=-1")).GetArrayLength());
        Assert.Equal(0, (await _store.GetAsync("/api/admin/finance/idle-products?days=999999")).GetArrayLength());
    }

    [Theory]
    [InlineData("from=2026-02-02&to=2026-02-01")]
    [InlineData("from=2025-01-01&to=2026-06-01")]
    [InlineData("from=0001-01-01&to=0001-01-02")]
    [InlineData("to=9999-12-31")]
    [InlineData("from=ayer")]
    public async Task Summary_RejectsInvalidPeriods(string query)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _store.Http.GetAsync($"/api/admin/finance/summary?{query}")).StatusCode);
    }

    [Theory]
    [InlineData("2026-12-01", "2026-12-30", "2026-11-01", "2026-11-30")] // mes en curso
    [InlineData("2026-03-01", "2026-03-31", "2026-02-01", "2026-02-28")] // mes completo
    [InlineData("2026-03-01", "2026-03-30", "2026-02-01", "2026-02-28")] // el anterior es más corto
    [InlineData("2026-01-01", "2026-01-10", "2025-12-01", "2025-12-10")]
    [InlineData("2026-05-10", "2026-05-16", "2026-05-03", "2026-05-09")]
    public void PreviousPeriod_IsComparable(string from, string to, string previousFrom, string previousTo)
    {
        Assert.Equal(new FinancePeriod(DateOnly.Parse(previousFrom), DateOnly.Parse(previousTo)), new FinancePeriod(DateOnly.Parse(from), DateOnly.Parse(to)).Previous());
    }

    // --- Errores y extremos: gastos ---

    [Fact]
    public async Task VoidedExpense_StopsCounting_AndCannotBeEdited()
    {
        var body = new { amount = 100, category = "Otro", description = "Letrero", method = "Efectivo", requestId = Guid.NewGuid() };
        var expense = await _store.PostAsync("/api/admin/expenses", body);
        Assert.Equal(Id(expense), Id(await _store.PostAsync("/api/admin/expenses", body)));

        await _store.PostAsync($"/api/admin/expenses/{Id(expense)}/void", new { reason = "Duplicado" });

        var list = await _store.GetAsync("/api/admin/expenses");
        Assert.Equal((0m, 1), (Amount(list, "totalAmount"), list.GetProperty("expenses").GetProperty("totalCount").GetInt32()));
        Assert.Equal(0, Amount(await FiguresAsync(), "expenses"));
        Assert.Equal(HttpStatusCode.BadRequest, (await _store.Http.PutAsJsonAsync($"/api/admin/expenses/{Id(expense)}", body)).StatusCode);
    }

    [Theory]
    [InlineData("""{"amount":0,"category":"Alquiler","method":"Efectivo"}""")]
    [InlineData("""{"amount":1.234,"category":"Alquiler","method":"Efectivo"}""")]
    [InlineData("""{"amount":1,"category":"Mercancia","method":"Efectivo"}""")]
    [InlineData("""{"amount":1,"category":99,"method":"Efectivo"}""")]
    [InlineData("""{"amount":1,"category":"Otro","method":"Efectivo"}""")]
    [InlineData("""{"amount":1,"category":"Alquiler","method":"Efectivo","spentOn":"2999-01-01"}""")]
    public async Task Expense_RejectsInvalidData(string json)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _store.Http.PostAsJsonAsync("/api/admin/expenses", JsonDocument.Parse(json).RootElement)).StatusCode);
    }

    [Fact]
    public async Task RecurringExpense_CatchesUp_WithoutRepeatingMonths()
    {
        var start = new DateOnly(StoreClock.Today.Year, StoreClock.Today.Month, 1).AddMonths(-2);
        object Body(decimal amount, int day, bool isActive = true, DateOnly? startsOn = null) =>
            new { amount, category = "Alquiler", method = "Efectivo", dayOfMonth = day, isActive, startsOn };
        async Task<int> CountAsync() => (await _store.GetAsync("/api/admin/expenses")).GetProperty("expenses").GetProperty("totalCount").GetInt32();

        var url = $"/api/admin/recurring-expenses/{Id(await _store.PostAsync("/api/admin/recurring-expenses", Body(1000, 1, startsOn: start)))}";
        Assert.Equal(3, await CountAsync());

        await _store.PutAsync(url, Body(1200, 1, isActive: false));
        await _store.PutAsync(url, Body(1200, 1));                       // reactivar
        await _store.PutAsync(url, Body(1200, 1, startsOn: start));      // intentar repetir desde el principio
        using (var scope = _factory.Services.CreateScope())
        {
            await RecurringExpenseGenerator.GenerateDueAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), StoreClock.Today, default);
        }

        Assert.Equal(3, await CountAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await _store.Http.DeleteAsync(url)).StatusCode);
        Assert.Equal(3, await CountAsync());
    }

    [Fact]
    public void RecurringExpense_UsesTheLastDay_InShortMonths()
    {
        var recurring = new RecurringExpense { DayOfMonth = 31 };
        var january = recurring.FirstDueFrom(new DateOnly(2027, 1, 31));
        var february = recurring.DueAfter(january);

        Assert.Equal(new DateOnly(2027, 2, 28), february);
        Assert.Equal(new DateOnly(2027, 3, 31), recurring.DueAfter(february));
    }

    [Theory]
    [InlineData("/api/admin/finance/summary")]
    [InlineData("/api/admin/finance/top-products")]
    [InlineData("/api/admin/finance/idle-products")]
    [InlineData("/api/admin/expenses")]
    [InlineData("/api/admin/recurring-expenses")]
    public async Task Finance_RequiresLogin(string url)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync(url)).StatusCode);
    }
}
