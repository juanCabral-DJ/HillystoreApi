using FluentValidation;
using HillyStore.Application.Common.Exceptions;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.DTOs;
using HillyStore.Application.Sales;
using HillyStore.Application.Shein;
using HillyStore.Domain.Entities;
using HillyStore.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ValidationException = HillyStore.Application.Common.Exceptions.ValidationException;

namespace HillyStore.Api.Endpoints.Admin;

public static class AdminSaleReturnEndpoints
{
    public static RouteGroupBuilder MapAdminSaleReturnEndpoints(this RouteGroupBuilder group)
    {
        var sales = group.MapGroup("/sales/{id:int}").WithTags("Admin - Ventas y Cobros");

        sales.MapPost("/returns", CreateReturn)
            .WithName("CreateSaleReturn")
            .WithSummary("Devolver parte de una venta: ajusta inventario, total y dinero")
            .Produces<SaleDto>();

        sales.MapPut("/items/{itemId:int}/cost", SetItemCost)
            .WithName("SetSaleItemCost")
            .WithSummary("Completar o corregir el costo de una línea ya vendida")
            .Produces<SaleDto>();

        return group;
    }

    private static async Task<IResult> CreateReturn(
        [FromRoute] int id,
        [FromBody] CreateSaleReturnRequest request,
        [FromServices] IValidator<CreateSaleReturnRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        var sale = await context.LoadSaleAsync(id, cancellationToken);
        if (request.RequestId is { } requestId && sale.Returns.Any(r => r.RequestId == requestId))
        {
            return TypedResults.Ok(SaleMapper.ToDto(sale));
        }

        sale.EnsureNotCancelled();
        var products = await SaleRestock.LoadProductsAsync(context, sale.Items, request.Items.Select(i => i.Shein?.ProductId), cancellationToken);
        var saleReturn = new SaleReturn { RequestId = request.RequestId, Reason = request.Reason.Trim() };
        for (var i = 0; i < request.Items.Count; i++)
        {
            saleReturn.Items.Add(ReturnItem(context, products, sale, request.Items[i], $"items[{i}]"));
        }

        if (sale.Items.All(i => i.KeptQuantity == 0))
        {
            throw new ValidationException("items", "Se devuelve todo lo que queda de la venta: anúlala en su lugar.");
        }

        saleReturn.Amount = Math.Min(saleReturn.Items.Sum(i => i.Amount), sale.Total);
        sale.Returns.Add(saleReturn);
        sale.ReturnedAmount += saleReturn.Amount;
        sale.Total -= saleReturn.Amount;
        if (sale.PaidAmount > sale.Total)
        {
            sale.Refund(sale.PaidAmount - sale.Total, request.RefundMethod);
        }

        LoyaltyProgram.Settle(sale, await context.StoreSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken));
        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.Ok(SaleMapper.ToDto(sale));
    }

    private static SaleReturnItem ReturnItem(IAppDbContext context, Dictionary<int, Product> products, Sale sale, SaleReturnItemInput input, string path)
    {
        var item = sale.Items.FirstOrDefault(i => i.Id == input.SaleItemId)
            ?? throw new ValidationException($"{path}.saleItemId", "Esa prenda no pertenece a la venta.");
        if (input.Quantity > item.KeptQuantity)
        {
            throw new ValidationException($"{path}.quantity", $"Solo quedan {item.KeptQuantity} de '{item.Description}' por devolver.");
        }

        // Diferencia entre acumulados: los céntimos del redondeo no se pierden al devolver por partes
        var before = Money.Round(SaleMath.ValueOf(sale, item, item.ReturnedQuantity));
        item.ReturnedQuantity += input.Quantity;
        var amount = Money.Round(SaleMath.ValueOf(sale, item, item.ReturnedQuantity)) - before;

        if (item.Kind == SaleItemKind.Shein)
        {
            SheinFulfillment.Release(context, products, sale, item, input.Quantity,
                input.IsDamaged ? new SheinReleaseInput(SheinOutcome.Perdida) : input.Shein, $"{path}.shein");
            if (item is { KeptQuantity: 0, SheinOrder: not null })
            {
                item.SheinOrder.Status = SheinStatus.Cancelado;
            }

            return new SaleReturnItem { SaleItemId = item.Id, Quantity = input.Quantity, Amount = amount, IsDamaged = input.IsDamaged };
        }

        var restocked = SaleRestock.Return(context, products, sale, item, input.Quantity, StockMovementType.Devolucion, input.IsDamaged);
        // Sin inventario, solo se recupera el costo de una prenda del catálogo en buen estado
        var backOnTheShelf = !input.IsDamaged && item.ProductId is { } productId && products.ContainsKey(productId);
        if (restocked || backOnTheShelf)
        {
            item.RecoveredQuantity += input.Quantity;
        }

        return new SaleReturnItem { SaleItemId = item.Id, Quantity = input.Quantity, Amount = amount, IsDamaged = input.IsDamaged };
    }

    private static async Task<IResult> SetItemCost(
        [FromRoute] int id,
        [FromRoute] int itemId,
        [FromBody] SetSaleItemCostRequest request,
        [FromServices] IValidator<SetSaleItemCostRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        var sale = await context.LoadSaleAsync(id, cancellationToken);
        var item = sale.Items.FirstOrDefault(i => i.Id == itemId) ?? throw new NotFoundException("Línea de venta", itemId);

        item.UnitCost = request.UnitCost;
        if (request.ApplyToProduct && item.ProductId is { } productId)
        {
            var others = await context.SaleItems.Where(i => i.ProductId == productId && i.UnitCost == null).ToListAsync(cancellationToken);
            others.ForEach(i => i.UnitCost = request.UnitCost);
        }

        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.Ok(SaleMapper.ToDto(sale));
    }
}
