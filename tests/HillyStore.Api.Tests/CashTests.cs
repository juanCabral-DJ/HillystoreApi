using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClosedXML.Excel;
using HillyStore.Application.Common;
using static HillyStore.Api.Tests.StoreClient;

namespace HillyStore.Api.Tests;

public sealed class CashTests : IAsyncLifetime
{
    private const string Url = "/api/admin/cash";
    private readonly ApiFactory _factory = new();
    private StoreClient _store = null!;

    public async Task InitializeAsync() => _store = await StoreClient.CreateAsync(_factory);

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private static decimal Amount(JsonElement json, string property) => json.GetProperty(property).GetDecimal();

    private static int Id(JsonElement json) => json.GetProperty("id").GetInt32();

    private Task<JsonElement> PayAsync(decimal amount, string method = "Efectivo", object? customer = null) =>
        _store.SellAsync(new { customer, items = new[] { Shein(amount) }, payment = new { amount, method } });

    private Task<JsonElement> CloseAsync(decimal counted, decimal? opening = null, decimal taken = 0) =>
        _store.PostAsync($"{Url}/closings", new { countedAmount = counted, openingAmount = opening, takenAmount = taken });

    private async Task AssertRejectedAsync(string url, object body) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await _store.Http.PostAsJsonAsync(url, body)).StatusCode);

    // --- Flujos correctos ---

    [Fact]
    public async Task Closing_ComparesCountedWithExpected()
    {
        var sale = await PayAsync(300);
        await PayAsync(999, "Transferencia");
        await _store.PostAsync($"/api/admin/sales/{Id(sale)}/cancel", new { reason = "x", refundPayments = true, refundMethod = "Efectivo" });
        await PayAsync(500);
        await _store.PostAsync("/api/admin/expenses", new { amount = 50, category = "Transporte", method = "Efectivo" });
        await _store.PostAsync("/api/admin/expenses", new { amount = 70, category = "Transporte", method = "Transferencia" });
        await _store.PostAsync($"{Url}/movements", new { type = "Salida", amount = 120, reason = "Compra de mercancía" });
        await _store.PostAsync($"{Url}/movements", new { type = "Entrada", amount = 20, reason = "Cambio" });

        var closing = await CloseAsync(counted: 440, opening: 100, taken: 340);

        // 100 + 800 + 20 − 300 − 50 − 120 = 450
        Assert.Equal((450m, -10m, 100m), (Amount(closing, "expected"), Amount(closing, "difference"), Amount(closing, "left")));
    }

    [Fact]
    public async Task NextPeriod_StartsWithWhatWasLeft()
    {
        await PayAsync(300);
        await CloseAsync(counted: 300, opening: 0, taken: 250);
        await PayAsync(40);

        var status = await _store.GetAsync(Url);

        Assert.False(status.GetProperty("isFirst").GetBoolean());
        Assert.Equal((50m, 40m, 90m), (Amount(status, "opening"), Amount(status, "payments"), Amount(status, "expected")));
    }

    // --- Errores y extremos ---

    [Fact]
    public async Task Closing_RejectsInvalidRequests()
    {
        await AssertRejectedAsync($"{Url}/closings", new { countedAmount = 10 });                                       // primer cierre sin fondo
        await AssertRejectedAsync($"{Url}/closings", new { openingAmount = 0 });                                        // sin conteo
        await AssertRejectedAsync($"{Url}/closings", new { countedAmount = -1, openingAmount = 0 });
        await AssertRejectedAsync($"{Url}/closings", new { countedAmount = 10, openingAmount = 0, takenAmount = 11 });  // retira más de lo contado
        await AssertRejectedAsync($"{Url}/movements", new { type = "Salida", amount = 0, reason = "x" });
        await AssertRejectedAsync($"{Url}/movements", new { type = "Salida", amount = 1, reason = " " });
        await AssertRejectedAsync($"{Url}/movements", new { type = 9, amount = 1, reason = "x" });

        await CloseAsync(counted: 0, opening: 0);
        await AssertRejectedAsync($"{Url}/closings", new { countedAmount = 10, openingAmount = 5 });                    // ya no se indica
    }

    [Fact]
    public async Task OnlyTheLastClosing_CanBeVoided()
    {
        await PayAsync(100);
        var (first, second) = (await CloseAsync(100, opening: 0), await CloseAsync(100));
        await AssertRejectedAsync($"{Url}/closings/{Id(first)}/void", new { reason = "x" });

        await _store.PostAsync($"{Url}/closings/{Id(second)}/void", new { reason = "x" });
        await _store.PostAsync($"{Url}/closings/{Id(first)}/void", new { reason = "x" });

        var status = await _store.GetAsync(Url);
        Assert.True(status.GetProperty("isFirst").GetBoolean());
        Assert.Equal(100, Amount(status, "expected"));
        await AssertRejectedAsync($"{Url}/closings/{Id(first)}/void", new { reason = "x" });
    }

    [Fact]
    public async Task Movement_CanBeVoidedOnlyBeforeClosing()
    {
        var mistake = await _store.PostAsync($"{Url}/movements", new { type = "Salida", amount = 30, reason = "x" });
        var closed = await _store.PostAsync($"{Url}/movements", new { type = "Salida", amount = 5, reason = "x" });
        Assert.Equal(HttpStatusCode.NoContent, (await _store.Http.PostAsJsonAsync($"{Url}/movements/{Id(mistake)}/void", new { })).StatusCode);

        var closing = await CloseAsync(counted: 0, opening: 5);

        Assert.Equal(0, Amount(closing, "difference"));
        await AssertRejectedAsync($"{Url}/movements/{Id(closed)}/void", new { });
        await AssertRejectedAsync($"{Url}/movements/{Id(mistake)}/void", new { });
    }

    [Fact]
    public async Task ExpenseOfAnEarlierDay_RegisteredLate_IsNotSubtracted()
    {
        await CloseAsync(counted: 100, opening: 100);
        await _store.PostAsync("/api/admin/expenses", new { amount = 30, category = "Transporte", method = "Efectivo", spentOn = StoreClock.Today.AddDays(-1) });

        Assert.Equal(100, Amount(await _store.GetAsync(Url), "expected"));
    }

    [Fact]
    public async Task RepeatedClosing_IsSavedOnce()
    {
        var body = new { countedAmount = 10, openingAmount = 10, requestId = Guid.NewGuid() };
        Assert.Equal(Id(await _store.PostAsync($"{Url}/closings", body)), Id(await _store.PostAsync($"{Url}/closings", body)));
    }

    [Fact]
    public async Task Excel_ContainsEveryReport_AndNeverRunsFormulas()
    {
        var product = await _store.CreateProductAsync(price: 100, sizes: ["S", "M"], cost: 40);
        await _store.CountAsync(product, ("S", 5));
        await _store.SellAsync(new { customer = new { name = "=1+1" }, items = new[] { Item(product, "S", 2) }, payment = new { amount = 50, method = "Efectivo" }, notes = "x" });
        await _store.SellAsync(new { customer = new { name = "Ana\u0001" }, items = new[] { Shein(10) } });
        await _store.PostAsync("/api/admin/expenses", new { amount = 25, category = "Otro", description = "Letrero", method = "Efectivo" });

        var response = await _store.Http.GetAsync("/api/admin/exports/excel");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.EndsWith(".xlsx", response.Content.Headers.ContentDisposition!.FileNameStar ?? response.Content.Headers.ContentDisposition.FileName);
        using var workbook = new XLWorkbook(await response.Content.ReadAsStreamAsync());
        Assert.Equal(["Resumen", "Ventas", "Prendas vendidas", "Cobros", "Gastos", "Por cobrar", "Inventario"], workbook.Worksheets.Select(w => w.Name));
        var sales = workbook.Worksheet("Ventas");
        Assert.Equal(("=1+1", false, 150d), (sales.Cell("C2").GetString(), sales.Cell("C2").HasFormula, sales.Cell("K2").GetDouble()));
        Assert.Equal(StoreClock.Today.ToDateTime(TimeOnly.MinValue), sales.Cell("B2").GetDateTime());
        Assert.Equal(120, workbook.Worksheet("Prendas vendidas").Cell("K2").GetDouble());
        Assert.True(workbook.Worksheet("Inventario").Cell("D3").IsEmpty()); // talla M sin contar
    }

    [Theory]
    [InlineData("?from=2020-01-01&to=2020-01-02", HttpStatusCode.OK)] // sin datos
    [InlineData("?from=2026-02-02&to=2026-02-01", HttpStatusCode.BadRequest)]
    [InlineData("?from=ayer", HttpStatusCode.BadRequest)]
    public async Task Excel_ValidatesThePeriod(string query, HttpStatusCode expected)
    {
        Assert.Equal(expected, (await _store.Http.GetAsync($"/api/admin/exports/excel{query}")).StatusCode);
    }
}
