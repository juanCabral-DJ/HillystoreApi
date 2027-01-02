using FluentValidation;
using HillyStore.Application.Common;
using HillyStore.Application.Common.Exceptions;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.Common.Models;
using HillyStore.Application.DTOs;
using HillyStore.Application.Sales;
using HillyStore.Application.Shein;
using HillyStore.Domain.Entities;
using HillyStore.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ValidationException = HillyStore.Application.Common.Exceptions.ValidationException;

namespace HillyStore.Api.Endpoints.Admin;

public static class AdminSheinEndpoints
{
    public static RouteGroupBuilder MapAdminSheinEndpoints(this RouteGroupBuilder group)
    {
        var orders = group.MapGroup("/shein-orders").WithTags("Admin - Encargos de Shein");

        orders.MapGet("/", GetOrders)
            .WithName("GetSheinOrders")
            .WithSummary("Encargos por estado; sin filtro, los que faltan por entregar")
            .Produces<PaginatedResponse<SheinOrderDto>>();

        orders.MapGet("/summary", GetSummary)
            .WithName("GetSheinSummary")
            .WithSummary("Cuántos encargos hay en cada paso, atrasados y sin anticipo")
            .Produces<SheinSummaryDto>();

        orders.MapPost("/purchase", Purchase)
            .WithName("PurchaseSheinOrders")
            .WithSummary("Registrar una compra a Shein: uno o varios encargos, con el envío repartido")
            .Produces<SheinPurchaseDto>(StatusCodes.Status201Created);

        orders.MapPost("/status", ChangeStatus)
            .WithName("ChangeSheinStatus")
            .WithSummary("Pasar uno o varios encargos a otro estado")
            .Produces<IReadOnlyList<SheinOrderDto>>();

        var purchases = group.MapGroup("/shein-purchases").WithTags("Admin - Encargos de Shein");

        purchases.MapGet("/", GetPurchases)
            .WithName("GetSheinPurchases")
            .WithSummary("Compras hechas a Shein con los encargos de cada una")
            .Produces<PaginatedResponse<SheinPurchaseDto>>();

        purchases.MapPost("/{id:int}/status", MovePurchase)
            .WithName("MoveSheinPurchase")
            .WithSummary("Marcar que una compra completa va en camino o llegó")
            .Produces<SheinPurchaseDto>();

        return group;
    }

    private static async Task<IResult> GetOrders(
        [AsParameters] SheinFilterParams filters,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var today = StoreClock.Today;
        var query = WithSale(context.SheinOrders.AsNoTracking());
        query = filters.Status is { } status
            ? query.Where(o => o.Status == status)
            : query.Where(o => o.Status != SheinStatus.Entregado && o.Status != SheinStatus.Cancelado);

        if (filters.Late == true)
        {
            query = query.Where(o => (o.Status == SheinStatus.Comprado || o.Status == SheinStatus.EnCamino) && o.ExpectedOn < today);
        }

        if (!string.IsNullOrWhiteSpace(filters.Search))
        {
            var search = filters.Search.Trim().ToLower();
            var number = int.TryParse(search, out var parsed) ? parsed : 0;
            query = query.Where(o => o.SaleItem.SaleId == number
                || o.SaleItem.Description.ToLower().Contains(search)
                || (o.Purchase != null && o.Purchase.SupplierOrderNumber != null && o.Purchase.SupplierOrderNumber.ToLower().Contains(search))
                || (o.TrackingNumber != null && o.TrackingNumber.ToLower().Contains(search))
                || (o.SaleItem.Sale.Customer != null && (o.SaleItem.Sale.Customer.Name.ToLower().Contains(search)
                    || (o.SaleItem.Sale.Customer.Phone != null && o.SaleItem.Sale.Customer.Phone.Contains(search)))));
        }

        var paging = new PageParams(filters.Page, filters.PageSize);
        var deposit = await DepositPercentageAsync(context, cancellationToken);
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(o => o.SaleItem.Sale.SoldAt) // el que más lleva esperando, primero
            .ThenBy(o => o.Id)
            .Skip(paging.Offset)
            .Take(paging.SafePageSize)
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(new PaginatedResponse<SheinOrderDto>(
            items.Select(o => ToDto(o, today, deposit)).ToList(), totalCount, paging.SafePage, paging.SafePageSize));
    }

    private static async Task<IResult> GetSummary([FromServices] IAppDbContext context, CancellationToken cancellationToken)
    {
        var today = StoreClock.Today;
        var deposit = await DepositPercentageAsync(context, cancellationToken);
        var orders = context.SheinOrders.AsNoTracking();
        var counts = await orders.GroupBy(o => o.Status).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);

        return TypedResults.Ok(new SheinSummaryDto(
            counts.GetValueOrDefault(SheinStatus.PorComprar),
            counts.GetValueOrDefault(SheinStatus.Comprado),
            counts.GetValueOrDefault(SheinStatus.EnCamino),
            counts.GetValueOrDefault(SheinStatus.Llego),
            await orders.CountAsync(o => (o.Status == SheinStatus.Comprado || o.Status == SheinStatus.EnCamino) && o.ExpectedOn < today, cancellationToken),
            await orders.CountAsync(o => o.Status == SheinStatus.PorComprar && o.SaleItem.Sale.PaidAmount * 100 < o.SaleItem.Sale.Total * deposit, cancellationToken),
            counts.GetValueOrDefault(SheinStatus.Entregado)));
    }

    private static async Task<IResult> Purchase(
        [FromBody] PurchaseSheinOrdersRequest request,
        [FromServices] IValidator<PurchaseSheinOrdersRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        var orders = await LoadAsync(context, request.Items.Select(i => i.SaleItemId).ToList(), "items", cancellationToken);
        if (orders.Values.FirstOrDefault(o => o.Status != SheinStatus.PorComprar) is { } invalid)
        {
            throw new ValidationException("items", $"'{invalid.SaleItem.Description}' no está por comprar.");
        }

        var maxDays = await context.StoreSettings.Select(s => (int?)s.SheinMaxDays).FirstOrDefaultAsync(cancellationToken) ?? new StoreSettings().SheinMaxDays;
        var purchase = SheinFulfillment.Purchase(
            request.Items.Select(i => (orders[i.SaleItemId], i.UnitCost!.Value)).ToList(),
            request, request.PurchasedOn ?? StoreClock.Today, maxDays);
        context.SheinPurchases.Add(purchase);
        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.Created((string?)null, ToDto(purchase, StoreClock.Today, await DepositPercentageAsync(context, cancellationToken)));
    }

    private static async Task<IResult> GetPurchases(
        [AsParameters] SheinPurchaseFilterParams filters,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var query = context.SheinPurchases.AsNoTracking();
        if (filters.Open == true)
        {
            query = query.Where(p => p.Orders.Any(o => o.Status == SheinStatus.Comprado || o.Status == SheinStatus.EnCamino));
        }

        var paging = new PageParams(filters.Page, filters.PageSize);
        var deposit = await DepositPercentageAsync(context, cancellationToken);
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await WithOrders(query)
            .OrderByDescending(p => p.PurchasedOn)
            .ThenByDescending(p => p.Id)
            .Skip(paging.Offset)
            .Take(paging.SafePageSize)
            .ToListAsync(cancellationToken);
        return TypedResults.Ok(new PaginatedResponse<SheinPurchaseDto>(
            items.Select(p => ToDto(p, StoreClock.Today, deposit)).ToList(), totalCount, paging.SafePage, paging.SafePageSize));
    }

    private static async Task<IResult> MovePurchase(
        [FromRoute] int id,
        [FromBody] MoveSheinPurchaseRequest request,
        [FromServices] IValidator<MoveSheinPurchaseRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        var purchase = await WithOrders(context.SheinPurchases).FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
            ?? throw new NotFoundException("Compra a Shein", id);

        // Lo que ya llegó, se entregó o se canceló no retrocede
        var behind = purchase.Orders.Where(o => o.Status < request.Status).ToList();
        if (behind.Count == 0)
        {
            throw new ValidationException("status", "Ningún encargo de esta compra está pendiente de ese paso.");
        }

        behind.ForEach(o => SheinFulfillment.MoveTo(o, request.Status, request.On ?? StoreClock.Today, request.TrackingNumber, "status"));
        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.Ok(ToDto(purchase, StoreClock.Today, await DepositPercentageAsync(context, cancellationToken)));
    }

    private static async Task<IResult> ChangeStatus(
        [FromBody] ChangeSheinStatusRequest request,
        [FromServices] IValidator<ChangeSheinStatusRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        var orders = await LoadAsync(context, request.SaleItemIds.Distinct().ToList(), "saleItemIds", cancellationToken);
        if (request.Status == SheinStatus.PorComprar)
        {
            await RemoveEmptiedPurchasesAsync(context, orders.Values, cancellationToken);
        }

        foreach (var order in orders.Values)
        {
            SheinFulfillment.MoveTo(order, request.Status, request.On ?? StoreClock.Today, request.TrackingNumber, "saleItemIds");
        }

        await context.SaveChangesAsync(cancellationToken);
        return await ToResultAsync(context, orders.Values, cancellationToken);
    }

    /// <summary>Una compra a la que se le quitan todos sus encargos se registró por error.</summary>
    private static async Task RemoveEmptiedPurchasesAsync(IAppDbContext context, ICollection<SheinOrder> leaving, CancellationToken cancellationToken)
    {
        var leavingIds = leaving.Select(o => o.Id).ToList();
        var purchaseIds = leaving.Select(o => o.PurchaseId).OfType<int>().Distinct().ToList();
        var emptied = await context.SheinPurchases
            .Where(p => purchaseIds.Contains(p.Id) && p.Orders.All(o => leavingIds.Contains(o.Id)))
            .ToListAsync(cancellationToken);
        context.SheinPurchases.RemoveRange(emptied);
    }

    private static IQueryable<SheinPurchase> WithOrders(IQueryable<SheinPurchase> purchases) =>
        purchases.Include(p => p.Orders).ThenInclude(o => o.SaleItem).ThenInclude(i => i.Sale).ThenInclude(s => s.Customer);

    private static IQueryable<SheinOrder> WithSale(IQueryable<SheinOrder> orders) =>
        orders.Include(o => o.Purchase).Include(o => o.SaleItem).ThenInclude(i => i.Sale).ThenInclude(s => s.Customer);

    private static async Task<Dictionary<int, SheinOrder>> LoadAsync(IAppDbContext context, List<int> saleItemIds, string property, CancellationToken cancellationToken)
    {
        var orders = await WithSale(context.SheinOrders).Where(o => saleItemIds.Contains(o.SaleItemId)).ToDictionaryAsync(o => o.SaleItemId, cancellationToken);
        return orders.Count == saleItemIds.Count
            ? orders
            : throw new ValidationException(property, $"No existe el encargo {saleItemIds.First(id => !orders.ContainsKey(id))}.");
    }

    private static async Task<int> DepositPercentageAsync(IAppDbContext context, CancellationToken cancellationToken) =>
        await context.StoreSettings.Select(s => (int?)s.DepositPercentage).FirstOrDefaultAsync(cancellationToken) ?? new StoreSettings().DepositPercentage;

    private static async Task<IResult> ToResultAsync(IAppDbContext context, IEnumerable<SheinOrder> orders, CancellationToken cancellationToken)
    {
        var deposit = await DepositPercentageAsync(context, cancellationToken);
        return TypedResults.Ok(orders.OrderBy(o => o.Id).Select(o => ToDto(o, StoreClock.Today, deposit)).ToList());
    }

    private static SheinPurchaseDto ToDto(SheinPurchase p, DateOnly today, int depositPercentage) => new(
        p.Id,
        p.SupplierOrderNumber,
        p.PurchasedOn,
        p.Orders.Max(o => o.ExpectedOn),
        p.ExtraCost,
        p.Orders.Sum(o => (o.PurchasedQuantity - o.RefundedQuantity) * (o.SaleItem.UnitCost ?? 0)),
        p.Orders.Select(o => o.SaleItem.Sale.CustomerId is { } customer ? (customer, 0) : (0, o.SaleItem.SaleId)).Distinct().Count(),
        p.Orders.Count(o => o.Status is SheinStatus.Comprado or SheinStatus.EnCamino),
        p.Orders.Any(o => o.IsLate(today)),
        p.Orders.OrderBy(o => o.Id).Select(o => ToDto(o, today, depositPercentage)).ToList());

    private static SheinOrderDto ToDto(SheinOrder o, DateOnly today, int depositPercentage)
    {
        var (item, sale) = (o.SaleItem, o.SaleItem.Sale);
        return new SheinOrderDto(
            o.SaleItemId, sale.Id, sale.SoldAt, sale.Customer?.Name, sale.Customer?.Phone,
            item.Description, item.SizeLabel, item.KeptQuantity, item.UnitCost,
            o.Status, o.Link, o.PurchaseId, o.Purchase?.SupplierOrderNumber, o.TrackingNumber,
            o.PurchasedOn, o.ExpectedOn, o.ArrivedOn, o.DeliveredOn,
            o.IsLate(today),
            o.Status == SheinStatus.Llego ? today.DayNumber - o.ArrivedOn?.DayNumber : null,
            sale.Total, sale.Balance,
            sale.PaidAmount * 100 >= sale.Total * depositPercentage,
            Money.Round(item.Total * item.KeptQuantity / item.Quantity));
    }
}
