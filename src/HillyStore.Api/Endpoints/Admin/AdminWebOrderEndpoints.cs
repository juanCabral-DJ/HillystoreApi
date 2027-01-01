using FluentValidation;
using HillyStore.Application.Catalog;
using HillyStore.Application.Common;
using HillyStore.Application.Common.Exceptions;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.Common.Models;
using HillyStore.Application.DTOs;
using HillyStore.Domain.Entities;
using HillyStore.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ValidationException = HillyStore.Application.Common.Exceptions.ValidationException;

namespace HillyStore.Api.Endpoints.Admin;

public static class AdminWebOrderEndpoints
{
    public static RouteGroupBuilder MapAdminWebOrderEndpoints(this RouteGroupBuilder group)
    {
        var orders = group.MapGroup("/web-orders").WithTags("Admin - Pedidos de la página");

        orders.MapGet("/", GetOrders)
            .WithName("GetWebOrders")
            .WithSummary("Pedidos de la página. Para confirmar uno, crea la venta con su webOrderId")
            .Produces<PaginatedResponse<WebOrderDto>>();

        orders.MapGet("/{id:int}", GetOrder)
            .WithName("GetWebOrder")
            .WithSummary("Detalle de un pedido, con precio y existencias de hoy")
            .Produces<WebOrderDto>();

        orders.MapPost("/{id:int}/reject", RejectOrder)
            .WithName("RejectWebOrder")
            .WithSummary("Rechazar un pedido falso o que no se concretó")
            .Produces<WebOrderDto>();

        return group;
    }

    private static async Task<IResult> GetOrders(
        [AsParameters] WebOrderFilterParams filters,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var expired = DateTime.UtcNow - WebOrder.Lifetime;
        var query = context.WebOrders.AsNoTracking();
        query = filters.Status switch
        {
            null => query,
            WebOrderStatus.Pendiente => query.Where(o => o.Status == WebOrderStatus.Pendiente && o.CreatedAt >= expired),
            WebOrderStatus.Caducado => query.Where(o => o.Status == WebOrderStatus.Pendiente && o.CreatedAt < expired),
            { } status => query.Where(o => o.Status == status)
        };

        if (!string.IsNullOrWhiteSpace(filters.Search))
        {
            var search = filters.Search.Trim().ToLower();
            var number = int.TryParse(search, out var parsed) ? parsed : 0;
            query = query.Where(o => o.Id == number || o.CustomerName.ToLower().Contains(search) || o.CustomerPhone.Contains(search));
        }

        var paging = new PageParams(filters.Page, filters.PageSize);
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await WithDetails(query)
            .OrderByDescending(o => o.Id)
            .Skip(paging.Offset)
            .Take(paging.SafePageSize)
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(new PaginatedResponse<WebOrderDto>(
            await ToDtosAsync(context, items, cancellationToken), totalCount, paging.SafePage, paging.SafePageSize));
    }

    private static async Task<IResult> GetOrder([FromRoute] int id, [FromServices] IAppDbContext context, CancellationToken cancellationToken) =>
        TypedResults.Ok((await ToDtosAsync(context, [await LoadAsync(context, id, cancellationToken)], cancellationToken))[0]);

    private static async Task<IResult> RejectOrder(
        [FromRoute] int id,
        [FromBody] RejectWebOrderRequest request,
        [FromServices] IValidator<RejectWebOrderRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        var order = await LoadAsync(context, id, cancellationToken);
        if (order.Status != WebOrderStatus.Pendiente)
        {
            throw new ValidationException("order", "Este pedido ya fue confirmado o rechazado.");
        }

        order.Status = WebOrderStatus.Rechazado;
        order.ResolvedAt = DateTime.UtcNow;
        order.RejectReason = request.Reason.Trim();
        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.Ok((await ToDtosAsync(context, [order], cancellationToken))[0]);
    }

    private static IQueryable<WebOrder> WithDetails(IQueryable<WebOrder> orders) =>
        orders.Include(o => o.Items).ThenInclude(i => i.Product!.Sizes);

    private static async Task<WebOrder> LoadAsync(IAppDbContext context, int id, CancellationToken cancellationToken) =>
        await WithDetails(context.WebOrders).FirstOrDefaultAsync(o => o.Id == id, cancellationToken) ?? throw new NotFoundException("Pedido", id);

    private static async Task<List<WebOrderDto>> ToDtosAsync(IAppDbContext context, List<WebOrder> orders, CancellationToken cancellationToken)
    {
        var phones = orders.Select(o => o.CustomerPhone).Distinct().ToList();
        var customers = await context.Customers.AsNoTracking()
            .Where(c => c.Phone != null && phones.Contains(c.Phone))
            .Select(c => new { c.Id, c.Phone })
            .ToListAsync(cancellationToken);
        var (now, today) = (DateTime.UtcNow, StoreClock.Today);

        return orders.Select(o => new WebOrderDto(
            o.Id,
            o.CurrentStatus(now),
            o.CustomerName,
            o.CustomerPhone,
            customers.FirstOrDefault(c => c.Phone == o.CustomerPhone)?.Id,
            o.Notes,
            o.CreatedAt,
            o.CreatedAt + WebOrder.Lifetime,
            o.ResolvedAt,
            o.RejectReason,
            o.SaleId,
            o.Items.OrderBy(i => i.Id).Select(i => new WebOrderItemDto(
                i.Id, i.Kind, i.ProductId, i.Description, i.SizeLabel, i.Quantity, i.QuotedPrice,
                i.Product?.CurrentPrice(today), Available(i), i.Link, i.Notes)).ToList())).ToList();
    }

    private static int? Available(WebOrderItem item)
    {
        if (item.Product is not { } product)
        {
            return null;
        }

        // La talla pudo quitarse del catálogo después del pedido: ya no queda ninguna
        return item.SizeLabel is null ? product.Quantity
            : product.Sizes.FirstOrDefault(s => s.Label == item.SizeLabel) is { } size ? size.Quantity
            : 0;
    }
}
