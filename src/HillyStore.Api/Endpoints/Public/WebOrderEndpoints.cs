using FluentValidation;
using HillyStore.Application.Catalog;
using HillyStore.Application.Common;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.Common.Models;
using HillyStore.Application.Common.Text;
using HillyStore.Application.DTOs;
using HillyStore.Domain.Entities;
using HillyStore.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ValidationException = HillyStore.Application.Common.Exceptions.ValidationException;

namespace HillyStore.Api.Endpoints.Public;

public static class WebOrderEndpoints
{
    public const string RateLimitPolicy = "web-orders";
    private const int MaxBodyBytes = 64 * 1024;

    public static RouteGroupBuilder MapWebOrderEndpoints(this RouteGroupBuilder group)
    {
        group.MapPost("/", CreateOrder)
            .RequireRateLimiting(RateLimitPolicy)
            .WithMetadata(new RequestSizeLimitAttribute(MaxBodyBytes))
            .WithName("CreateWebOrder")
            .WithSummary("Guardar un pedido de la página antes de abrir WhatsApp. No reserva existencias")
            .Produces<WebOrderReceiptDto>(StatusCodes.Status201Created)
            .Produces<ApiError>(StatusCodes.Status400BadRequest)
            .Produces<ApiError>(StatusCodes.Status429TooManyRequests);

        return group;
    }

    private static async Task<IResult> CreateOrder(
        [FromBody] CreateWebOrderRequest request,
        [FromServices] IValidator<CreateWebOrderRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        if (request.RequestId is { } requestId
            && await context.WebOrders.AsNoTracking().Include(o => o.Items).FirstOrDefaultAsync(o => o.RequestId == requestId, cancellationToken) is { } existing)
        {
            return TypedResults.Ok(ToReceipt(existing));
        }

        var order = new WebOrder
        {
            RequestId = request.RequestId,
            CustomerName = request.Name.Trim(),
            CustomerPhone = PhoneNumber.Normalize(request.Phone)!,
            Notes = Clean(request.Notes)
        };
        var ids = request.Items.Select(i => i.ProductId).OfType<int>().Distinct().ToList();
        var products = await context.Products.Include(p => p.Sizes).Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, cancellationToken);
        for (var i = 0; i < request.Items.Count; i++)
        {
            var input = request.Items[i];
            var item = input.Kind == SaleItemKind.Shein
                ? new WebOrderItem { Description = "Encargo de Shein", SizeLabel = StockLedger.NormalizeLabel(input.Size), Link = input.Link!.Trim() }
                : FromCatalog(products.GetValueOrDefault(input.ProductId!.Value), input, $"items[{i}]");
            item.Kind = input.Kind;
            item.Quantity = input.Quantity;
            item.Notes = Clean(input.Notes);
            order.Items.Add(item);
        }

        context.WebOrders.Add(order);
        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.Created((string?)null, ToReceipt(order));
    }

    private static WebOrderItem FromCatalog(Product? product, WebOrderItemInput input, string path)
    {
        if (product is null)
        {
            throw new ValidationException($"{path}.productId", "La prenda ya no está en el catálogo.");
        }

        // Solo revisa lo que la página ya muestra: no revela cuántas quedan
        var size = StockLedger.ResolveSize(product, input.Size, $"{path}.size");
        if (!product.IsAvailable || product.IsSoldOut || size is { InStock: false })
        {
            throw new ValidationException($"{path}.productId", $"'{product.Name}' está agotada{(size is null ? "" : $" en talla {size.Label}")}.");
        }

        return new WebOrderItem
        {
            Product = product,
            Description = product.Name,
            SizeLabel = size?.Label,
            QuotedPrice = product.CurrentPrice(StoreClock.Today)
        };
    }

    private static WebOrderReceiptDto ToReceipt(WebOrder order) =>
        new(order.Id, order.Items.Sum(i => (i.QuotedPrice ?? 0) * i.Quantity), order.Items.Any(i => i.Kind == SaleItemKind.Shein));

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
