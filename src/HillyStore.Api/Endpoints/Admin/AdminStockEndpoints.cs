using HillyStore.Application.Catalog;
using HillyStore.Application.Common;
using HillyStore.Domain.Enums;
using FluentValidation;
using HillyStore.Application.Common.Exceptions;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.Common.Models;
using HillyStore.Application.DTOs;
using HillyStore.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ValidationException = HillyStore.Application.Common.Exceptions.ValidationException;

namespace HillyStore.Api.Endpoints.Admin;

public static class AdminStockEndpoints
{
    public static RouteGroupBuilder MapAdminStockEndpoints(this RouteGroupBuilder group)
    {
        var stockGroup = group.MapGroup("/products/{productId:int}").WithTags("Admin - Inventario y Ofertas");

        stockGroup.MapPut("/stock", CountStock)
            .WithName("CountStock")
            .WithSummary("Fijar las existencias contadas (conteo inicial o ajuste)")
            .Produces<AdminProductDto>();

        stockGroup.MapPost("/stock/entries", AddStock)
            .WithName("AddStock")
            .WithSummary("Registrar una entrada con su motivo; en compras, el costo pasa a ser el de la prenda")
            .Produces<AdminProductDto>();

        stockGroup.MapPost("/stock/exits", RemoveStock)
            .WithName("RemoveStock")
            .WithSummary("Registrar una salida que no es una venta: daño, pérdida, regalo...")
            .Produces<AdminProductDto>();

        stockGroup.MapGet("/stock/movements", GetMovements)
            .WithName("GetStockMovements")
            .WithSummary("Historial de existencias de una prenda")
            .Produces<PaginatedResponse<StockMovementDto>>();

        stockGroup.MapPut("/offer", SetOffer)
            .WithName("SetProductOffer")
            .WithSummary("Poner o cambiar la oferta de una prenda")
            .Produces<AdminProductDto>();

        stockGroup.MapDelete("/offer", RemoveOffer)
            .WithName("RemoveProductOffer")
            .WithSummary("Quitar la oferta de una prenda");

        return group;
    }

    private static async Task<IResult> CountStock(
        [FromRoute] int productId,
        [FromBody] CountStockRequest request,
        [FromServices] IValidator<CountStockRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        var product = await LoadProductAsync(context, productId, cancellationToken);

        for (var i = 0; i < request.Lines.Count; i++)
        {
            var line = request.Lines[i];
            var size = StockLedger.ResolveSize(product, line.Size, $"lines[{i}].size");
            if (StockLedger.QuantityOf(product, size) != line.Quantity)
            {
                StockLedger.Set(context, product, size, line.Quantity, StockMovementType.Conteo, $"lines[{i}].quantity", note: request.Note);
            }
        }

        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.Ok(ProductMapper.ToAdmin(product, StoreClock.Today));
    }

    private static async Task<IResult> AddStock(
        [FromRoute] int productId,
        [FromBody] AddStockRequest request,
        [FromServices] IValidator<AddStockRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        var product = await LoadProductAsync(context, productId, cancellationToken);

        var unitCost = request.UnitCost ?? product.Cost;
        ChangeStock(context, product, request.Lines, +1, StockMovementType.Entrada, request.Reason!.Value, unitCost, request.Note);
        product.Cost = unitCost;

        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.Ok(ProductMapper.ToAdmin(product, StoreClock.Today));
    }

    private static async Task<IResult> RemoveStock(
        [FromRoute] int productId,
        [FromBody] RemoveStockRequest request,
        [FromServices] IValidator<RemoveStockRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        var product = await LoadProductAsync(context, productId, cancellationToken);

        // Guarda el costo del momento: así se puede saber cuánto dinero representó la pérdida
        ChangeStock(context, product, request.Lines, -1, StockMovementType.Salida, request.Reason!.Value, product.Cost, request.Note);

        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.Ok(ProductMapper.ToAdmin(product, StoreClock.Today));
    }

    private static void ChangeStock(IAppDbContext context, Product product, List<StockLineInput> lines, int sign,
        StockMovementType type, StockReason reason, decimal? unitCost, string? note)
    {
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var path = $"lines[{i}].quantity";
            var size = StockLedger.ResolveSize(product, line.Size, $"lines[{i}].size");
            if (StockLedger.QuantityOf(product, size) is not { } current)
            {
                throw new ValidationException(path, "Primero cuenta las existencias actuales: sin ese dato no se pueden registrar entradas ni salidas.");
            }

            var updated = current + sign * line.Quantity;
            if (updated < 0)
            {
                throw new ValidationException(path, $"Solo hay {current} unidades: no pueden salir {line.Quantity}.");
            }

            StockLedger.Set(context, product, size, updated, type, path, note: note, unitCost: unitCost, reason: reason);
        }
    }

    private static async Task<IResult> GetMovements(
        [FromRoute] int productId,
        [AsParameters] PageParams paging,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        if (!await context.Products.AnyAsync(p => p.Id == productId, cancellationToken))
        {
            throw new NotFoundException("Prenda", productId);
        }

        var query = context.StockMovements.AsNoTracking().Where(m => m.ProductId == productId);
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(m => m.Id)
            .Skip(paging.Offset)
            .Take(paging.SafePageSize)
            .Select(m => new StockMovementDto(m.Id, m.Type, m.Reason, m.SizeLabel, m.Change, m.QuantityAfter, m.UnitCost, m.SaleId, m.Note, m.CreatedAt))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(new PaginatedResponse<StockMovementDto>(items, totalCount, paging.SafePage, paging.SafePageSize));
    }

    private static async Task<IResult> SetOffer(
        [FromRoute] int productId,
        [FromBody] SetOfferRequest request,
        [FromServices] IValidator<SetOfferRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        var product = await LoadProductAsync(context, productId, cancellationToken);
        if (request.Price >= product.Price)
        {
            throw new ValidationException("price", $"La oferta debe ser menor que el precio normal (RD${product.Price:N2}).");
        }

        product.OfferPrice = request.Price;
        product.OfferStartsOn = request.StartsOn;
        product.OfferEndsOn = request.EndsOn;
        product.UpdatedAt = DateTime.UtcNow;

        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.Ok(ProductMapper.ToAdmin(product, StoreClock.Today));
    }

    private static async Task<IResult> RemoveOffer(
        [FromRoute] int productId,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var product = await LoadProductAsync(context, productId, cancellationToken);
        product.OfferPrice = null;
        product.OfferStartsOn = null;
        product.OfferEndsOn = null;
        product.UpdatedAt = DateTime.UtcNow;

        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.NoContent();
    }

    private static async Task<Product> LoadProductAsync(IAppDbContext context, int id, CancellationToken cancellationToken) =>
        await context.Products
            .Include(p => p.Category)
            .Include(p => p.Sizes)
            .Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
        ?? throw new NotFoundException("Prenda", id);
}
