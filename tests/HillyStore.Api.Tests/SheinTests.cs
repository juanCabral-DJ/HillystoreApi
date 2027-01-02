using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HillyStore.Application.Common;
using static HillyStore.Api.Tests.StoreClient;

namespace HillyStore.Api.Tests;

public sealed class SheinTests : IAsyncLifetime
{
    private const string Url = "/api/admin/shein-orders";
    private readonly ApiFactory _factory = new();
    private StoreClient _store = null!;

    public async Task InitializeAsync() => _store = await StoreClient.CreateAsync(_factory);

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private static int Id(JsonElement json) => json.GetProperty("id").GetInt32();

    private static int ItemId(JsonElement sale, int index = 0) => Id(sale.GetProperty("items")[index]);

    private Task<JsonElement> SellSheinAsync(decimal paid, params object[] items) =>
        _store.SellAsync(new { customer = new { name = "Ana" }, items, payment = new { amount = paid, method = "Efectivo" } });

    private Task<JsonElement> BuyAsync(decimal cost, decimal extraCost = 0, params int[] ids) =>
        _store.PostAsync($"{Url}/purchase", new { items = ids.Select(id => new { saleItemId = id, unitCost = cost }), extraCost, supplierOrderNumber = "GSH1" });

    private Task<JsonElement> MoveAsync(string status, params int[] ids) => _store.PostAsync($"{Url}/status", new { saleItemIds = ids, status });

    private async Task<JsonElement> FiguresAsync() => (await _store.GetAsync("/api/admin/finance/summary")).GetProperty("current");

    private async Task AssertRejectedAsync(string url, object body) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await _store.Http.PostAsJsonAsync(url, body)).StatusCode);

    private static decimal Amount(JsonElement json, string property) => json.GetProperty(property).GetDecimal();

    // --- Flujos correctos ---

    [Fact]
    public async Task Order_GoesFromPurchaseToDelivery()
    {
        var (ana, luz) = (await SellSheinAsync(50, Shein(100)), await SellSheinAsync(10, Shein(300)));
        var ids = new[] { ItemId(ana), ItemId(luz) };
        Assert.Equal(1, (await _store.GetAsync($"{Url}/summary")).GetProperty("toBuyWithoutDeposit").GetInt32());

        // 30 de envío repartido según el costo: 40 → 50 y 80 → 100
        var bought = await _store.PostAsync($"{Url}/purchase", new
        {
            items = new[] { new { saleItemId = ids[0], unitCost = 40 }, new { saleItemId = ids[1], unitCost = 80 } }, extraCost = 30
        });
        Assert.Equal((50m, 100m), (Amount(bought.GetProperty("orders")[0], "unitCost"), Amount(bought.GetProperty("orders")[1], "unitCost")));
        Assert.Equal(StoreClock.Today.AddDays(20).ToString("yyyy-MM-dd"), bought.GetProperty("expectedOn").GetString());

        await MoveAsync("EnCamino", ids);
        var arrived = await MoveAsync("Llego", ids);
        Assert.Equal((0, 290m), (arrived[1].GetProperty("daysWaiting").GetInt32(), Amount(arrived[1], "saleBalance")));
        await MoveAsync("Entregado", ids[0]);

        Assert.Equal(1, (await _store.GetAsync(Url)).GetProperty("totalCount").GetInt32());
        Assert.Equal(1, (await _store.GetAsync($"{Url}/summary")).GetProperty("delivered").GetInt32());
        var figures = await FiguresAsync();
        Assert.Equal((150m, 150m), (Amount(figures, "sheinPurchases"), Amount(figures, "costOfSales")));
    }

    [Fact]
    public async Task CancelledPurchase_CanMoveToTheCatalog()
    {
        var product = await _store.CreateProductAsync();
        await _store.CountAsync(product, (null, 1));
        var sale = await SellSheinAsync(50, Shein(100, quantity: 2));
        await BuyAsync(40, 0, ItemId(sale));

        var cancelled = await _store.PostAsync($"/api/admin/sales/{Id(sale)}/cancel", new
        {
            reason = "No la quiso", refundPayments = false, sheinItems = new[] { new { saleItemId = ItemId(sale), outcome = "Inventario", productId = product } }
        });

        Assert.Equal("Cancelado", cancelled.GetProperty("items")[0].GetProperty("sheinStatus").GetString());
        Assert.Equal(3, await _store.QuantityAsync(product));
        Assert.Equal((50m, 0m), (Amount(await FiguresAsync(), "netProfit"), Amount(await FiguresAsync(), "stockLosses")));
    }

    // --- Errores y extremos ---

    [Fact]
    public async Task WholePurchase_MovesTogether_WithoutPullingBackTheRest()
    {
        var (ana, luz, eva) = (await SellSheinAsync(50, Shein(100)), await SellSheinAsync(50, Shein(100)), await SellSheinAsync(50, Shein(100)));
        var purchase = await BuyAsync(40, 30, ItemId(ana), ItemId(luz), ItemId(eva));
        Assert.Equal((3, 3, 150m), (purchase.GetProperty("customerCount").GetInt32(), purchase.GetProperty("pending").GetInt32(), Amount(purchase, "totalCost")));
        await MoveAsync("Entregado", ItemId(ana));
        await _store.PostAsync($"/api/admin/sales/{Id(luz)}/cancel", new { reason = "x", refundPayments = false, sheinItems = new[] { new { saleItemId = ItemId(luz), outcome = "Perdida" } } });
        var url = $"/api/admin/shein-purchases/{Id(purchase)}/status";

        var arrived = await _store.PostAsync(url, new { status = "Llego" });

        Assert.Equal(["Entregado", "Cancelado", "Llego"], arrived.GetProperty("orders").EnumerateArray().Select(o => o.GetProperty("status").GetString()!));
        Assert.Equal(0, (await _store.GetAsync("/api/admin/shein-purchases?open=true")).GetProperty("totalCount").GetInt32());
        await AssertRejectedAsync(url, new { status = "Llego" });     // ya no queda nada por llegar
        await AssertRejectedAsync(url, new { status = "Entregado" }); // se entrega por cliente
        Assert.Equal(HttpStatusCode.NotFound, (await _store.Http.PostAsJsonAsync("/api/admin/shein-purchases/9999/status", new { status = "Llego" })).StatusCode);
    }

    [Fact]
    public async Task PurchaseByMistake_DisappearsWhenItsLastOrderLeaves()
    {
        var ids = new[] { ItemId(await SellSheinAsync(50, Shein(100))), ItemId(await SellSheinAsync(50, Shein(100))) };
        await BuyAsync(40, 0, ids);
        async Task<int> CountAsync() => (await _store.GetAsync("/api/admin/shein-purchases")).GetProperty("totalCount").GetInt32();

        await MoveAsync("PorComprar", ids[0]);
        Assert.Equal(1, await CountAsync());
        await MoveAsync("PorComprar", ids[1]);
        Assert.Equal(0, await CountAsync());
        await BuyAsync(40, 0, ids);
    }

    [Theory]
    [InlineData("Perdida", -30, 80)]      // 50 retenidos − 80 perdidos
    [InlineData("Reembolsado", 50, 0)]
    public async Task CancelledPurchase_CountsOnlyWhatWasLost(string outcome, decimal profit, decimal purchases)
    {
        var sale = await SellSheinAsync(50, Shein(100, quantity: 2));
        await BuyAsync(40, 0, ItemId(sale));

        await _store.PostAsync($"/api/admin/sales/{Id(sale)}/cancel", new { reason = "x", refundPayments = false, sheinItems = new[] { new { saleItemId = ItemId(sale), outcome } } });

        var figures = await FiguresAsync();
        Assert.Equal((profit, purchases), (Amount(figures, "netProfit"), Amount(figures, "sheinPurchases")));
    }

    [Fact]
    public async Task Cancel_AsksWhatToDo_OnlyWithPurchasedOrders()
    {
        var uncounted = await _store.CreateProductAsync();
        var sale = await SellSheinAsync(0.01m, Shein(100), Shein(50));
        await BuyAsync(40, 0, ItemId(sale));
        var url = $"/api/admin/sales/{Id(sale)}/cancel";

        await AssertRejectedAsync(url, new { reason = "x", refundPayments = false });
        await AssertRejectedAsync(url, new { reason = "x", refundPayments = false, sheinItems = new[] { new { saleItemId = ItemId(sale), outcome = "Inventario" } } });
        await AssertRejectedAsync(url, new { reason = "x", refundPayments = false, sheinItems = new[] { new { saleItemId = ItemId(sale), outcome = "Inventario", productId = uncounted } } });
        await AssertRejectedAsync(url, new { reason = "x", refundPayments = false, sheinItems = new[] { new { saleItemId = ItemId(sale), outcome = 99 } } });
        Assert.Equal("Pendiente", (await _store.GetAsync($"/api/admin/sales/{Id(sale)}")).GetProperty("status").GetString());

        // La segunda línea no se compró: no hace falta indicarla
        await _store.PostAsync(url, new { reason = "x", refundPayments = false, sheinItems = new[] { new { saleItemId = ItemId(sale), outcome = "Perdida" } } });
    }

    [Fact]
    public async Task ReturnedOrder_KeepsItsCostOnlyIfLost()
    {
        var sale = await SellSheinAsync(300, Shein(100, quantity: 3));
        await BuyAsync(40, 0, ItemId(sale));
        object Body(bool isDamaged, object? shein) => new { items = new[] { new { saleItemId = ItemId(sale), quantity = 1, isDamaged, shein } }, reason = "x", refundMethod = "Efectivo" };
        var url = $"/api/admin/sales/{Id(sale)}/returns";

        await AssertRejectedAsync(url, Body(false, null));
        await _store.PostAsync(url, Body(true, null));
        Assert.Equal(120, Amount(await FiguresAsync(), "costOfSales"));
        await _store.PostAsync(url, Body(false, new { outcome = "Reembolsado" }));

        var figures = await FiguresAsync();
        Assert.Equal((80m, 80m, 20m), (Amount(figures, "costOfSales"), Amount(figures, "sheinPurchases"), Amount(figures, "netProfit")));
    }

    [Fact]
    public async Task Status_RejectsImpossibleChanges()
    {
        var sale = await SellSheinAsync(50, Shein(100));
        var id = ItemId(sale);
        await AssertRejectedAsync($"{Url}/status", new { saleItemIds = new[] { id }, status = "EnCamino" }); // sin comprar
        await AssertRejectedAsync($"{Url}/status", new { saleItemIds = new[] { id }, status = "Cancelado" });
        await AssertRejectedAsync($"{Url}/status", new { saleItemIds = new[] { id, 9999 }, status = "PorComprar" });
        await AssertRejectedAsync($"{Url}/status", new { saleItemIds = Array.Empty<int>(), status = "Llego" });
        await AssertRejectedAsync($"{Url}/purchase", new { items = new[] { new { saleItemId = id } } }); // sin costo
        await AssertRejectedAsync($"{Url}/purchase", new { items = new object?[] { null } });
        await AssertRejectedAsync($"{Url}/purchase", new { items = new[] { new { saleItemId = id, unitCost = 1 } }, purchasedOn = "2999-01-01" });

        await BuyAsync(40, 0, id);
        await AssertRejectedAsync($"{Url}/purchase", new { items = new[] { new { saleItemId = id, unitCost = 1 } } }); // dos veces
        await AssertRejectedAsync($"{Url}/status", new { saleItemIds = new[] { id }, status = "Llego", on = StoreClock.Today.AddDays(-1) });
    }

    [Fact]
    public async Task GoingBack_ClearsLaterSteps()
    {
        var id = ItemId(await SellSheinAsync(50, Shein(100)));
        await BuyAsync(40, 0, id);
        await MoveAsync("Entregado", id);

        var inTransit = (await MoveAsync("EnCamino", id))[0];
        Assert.Equal((JsonValueKind.Null, JsonValueKind.Null), (inTransit.GetProperty("arrivedOn").ValueKind, inTransit.GetProperty("deliveredOn").ValueKind));

        await MoveAsync("PorComprar", id);
        Assert.Equal(0, Amount(await FiguresAsync(), "sheinPurchases"));
    }

    [Fact]
    public async Task ItemTotal_IsTheOrdersPrice_NotTheSales()
    {
        // 3 × 100 − 10 = 290; al devolver una quedan 2 de 3 partes
        var sale = await SellSheinAsync(0.01m, new { kind = "Shein", description = "Blusa", unitPrice = 100, quantity = 3, discountAmount = 10 }, Shein(500));
        Assert.Equal(290, Amount((await _store.GetAsync(Url)).GetProperty("items")[0], "itemTotal"));

        await _store.PostAsync($"/api/admin/sales/{Id(sale)}/returns", new { items = new[] { new { saleItemId = ItemId(sale), quantity = 1 } }, reason = "Ya no la quiere" });

        var order = (await _store.GetAsync(Url)).GetProperty("items")[0];
        Assert.Equal((193.33m, 2), (Amount(order, "itemTotal"), order.GetProperty("quantity").GetInt32()));
    }

    [Fact]
    public async Task LateOrders_AreReported()
    {
        var (late, onTime) = (ItemId(await SellSheinAsync(50, Shein(100))), ItemId(await SellSheinAsync(50, Shein(100))));
        object Buy(int id, int daysAgo) => new { items = new[] { new { saleItemId = id, unitCost = 0 } }, extraCost = 10, purchasedOn = StoreClock.Today.AddDays(-daysAgo) };
        await _store.PostAsync($"{Url}/purchase", Buy(late, 21));
        await _store.PostAsync($"{Url}/purchase", Buy(onTime, 20));

        var list = await _store.GetAsync($"{Url}?late=true");

        Assert.Equal(late, Assert.Single(list.GetProperty("items").EnumerateArray()).GetProperty("saleItemId").GetInt32());
        Assert.Equal(1, (await _store.GetAsync($"{Url}/summary")).GetProperty("late").GetInt32());
        await MoveAsync("Llego", late);
        Assert.Equal(0, (await _store.GetAsync($"{Url}/summary")).GetProperty("late").GetInt32());
    }
}
