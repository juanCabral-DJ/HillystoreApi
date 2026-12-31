using System.Linq.Expressions;
using HillyStore.Application.Catalog;
using HillyStore.Application.Common;
using HillyStore.Application.Common.Text;
using HillyStore.Application.Sales;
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

public static class AdminSaleEndpoints
{
    public static RouteGroupBuilder MapAdminSaleEndpoints(this RouteGroupBuilder group)
    {
        var sales = group.MapGroup("/sales").WithTags("Admin - Ventas y Cobros");

        sales.MapGet("/", GetSales)
            .WithName("GetSales")
            .WithSummary("Ventas con filtros por fecha, estado y cliente")
            .Produces<PaginatedResponse<SaleListItemDto>>();

        sales.MapGet("/{id:int}", GetSale)
            .WithName("GetSale")
            .WithSummary("Detalle de una venta con sus abonos")
            .Produces<SaleDto>();

        sales.MapPost("/", CreateSale)
            .WithName("CreateSale")
            .WithSummary("Registrar una venta: descuenta existencias y aplica ofertas, descuentos y fidelidad")
            .Produces<SaleDto>(StatusCodes.Status201Created)
            .Produces<ApiError>(StatusCodes.Status400BadRequest)
            .Produces<ApiError>(StatusCodes.Status409Conflict);

        sales.MapPost("/{id:int}/payments", AddPayment)
            .WithName("AddSalePayment")
            .WithSummary("Registrar un abono")
            .Produces<SaleDto>();

        sales.MapPost("/{id:int}/payments/{paymentId:int}/void", VoidPayment)
            .WithName("VoidSalePayment")
            .WithSummary("Anular un abono registrado por error")
            .Produces<SaleDto>();

        sales.MapPost("/{id:int}/cancel", CancelSale)
            .WithName("CancelSale")
            .WithSummary("Anular una venta: devuelve existencias y sellos")
            .Produces<SaleDto>();

        group.MapGet("/receivables", GetReceivables)
            .WithTags("Admin - Ventas y Cobros")
            .WithName("GetReceivables")
            .WithSummary("Clientes que deben, con la deuda más antigua primero")
            .Produces<ReceivablesDto>();

        return group;
    }

    private static async Task<IResult> GetSales(
        [AsParameters] SaleFilterParams filters,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var query = context.Sales.AsNoTracking();

        if (filters.From is { } from)
        {
            var start = StoreClock.StartOfDayUtc(from);
            query = query.Where(s => s.SoldAt >= start);
        }

        if (filters.To is { } to && to < DateOnly.MaxValue)
        {
            var end = StoreClock.StartOfDayUtc(to.AddDays(1));
            query = query.Where(s => s.SoldAt < end);
        }

        if (filters.CustomerId is { } customerId)
        {
            query = query.Where(s => s.CustomerId == customerId);
        }

        query = filters.Status switch
        {
            SaleStatus.Anulada => query.Where(s => s.CancelledAt != null),
            SaleStatus.Pagada => query.Where(s => s.CancelledAt == null && s.PaidAmount >= s.Total),
            SaleStatus.Pendiente => query.Where(HasBalance),
            _ => query
        };

        if (!string.IsNullOrWhiteSpace(filters.Search))
        {
            var search = filters.Search.Trim().ToLower();
            var number = int.TryParse(search, out var parsed) ? parsed : 0;
            query = query.Where(s => s.Id == number
                || (s.Customer != null && (s.Customer.Name.ToLower().Contains(search)
                    || (s.Customer.Phone != null && s.Customer.Phone.Contains(search)))));
        }

        var paging = new PageParams(filters.Page, filters.PageSize);
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(s => s.SoldAt)
            .ThenByDescending(s => s.Id)
            .Skip(paging.Offset)
            .Take(paging.SafePageSize)
            .Select(s => new SaleListItemDto(
                s.Id,
                s.CancelledAt != null ? SaleStatus.Anulada : s.PaidAmount >= s.Total ? SaleStatus.Pagada : SaleStatus.Pendiente,
                s.CustomerId,
                s.Customer != null ? s.Customer.Name : null,
                s.SoldAt,
                s.Items.Sum(i => i.Quantity),
                s.Total,
                s.PaidAmount,
                s.CancelledAt != null ? 0 : s.Total - s.PaidAmount))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(new PaginatedResponse<SaleListItemDto>(items, totalCount, paging.SafePage, paging.SafePageSize));
    }

    private static async Task<IResult> GetSale(
        [FromRoute] int id,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(SaleMapper.ToDto(await LoadSaleAsync(context, id, cancellationToken)));

    private static async Task<IResult> CreateSale(
        [FromBody] CreateSaleRequest request,
        [FromServices] IValidator<CreateSaleRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);

        // Reenvío de una venta ya guardada (doble toque o mala conexión)
        if (request.RequestId is { } requestId
            && await SalesWithDetails(context).FirstOrDefaultAsync(s => s.RequestId == requestId, cancellationToken) is { } existing)
        {
            return TypedResults.Ok(SaleMapper.ToDto(existing));
        }

        var settings = await context.StoreSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        var sale = new Sale
        {
            RequestId = request.RequestId,
            SoldAt = request.SoldAt?.UtcDateTime ?? DateTime.UtcNow,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            Customer = await ResolveCustomerAsync(context, request, cancellationToken)
        };

        await AddItemsAsync(context, sale, request.Items, cancellationToken);
        sale.Subtotal = sale.Items.Sum(i => i.Total);
        if (sale.Subtotal > Money.MaxTotal)
        {
            throw new ValidationException("items", "El total de la venta es demasiado grande.");
        }

        sale.DiscountAmount = request.RedeemReward
            ? RedeemReward(sale, settings)
            : Discount(sale.Subtotal, request.DiscountPercentage, request.DiscountAmount, "discountAmount");
        sale.Total = sale.Subtotal - sale.DiscountAmount;

        if (request.Payment is { } payment)
        {
            RegisterPayment(sale, payment, "payment.amount");
        }

        if (sale.Balance > 0 && sale.Customer is null)
        {
            throw new ValidationException("customer", "La venta queda con saldo pendiente: indica el cliente.");
        }

        LoyaltyProgram.Settle(sale, settings);
        context.Sales.Add(sale);
        await context.SaveChangesAsync(cancellationToken);

        return TypedResults.Created($"/api/admin/sales/{sale.Id}", SaleMapper.ToDto(sale));
    }

    private static async Task<IResult> AddPayment(
        [FromRoute] int id,
        [FromBody] AddPaymentRequest request,
        [FromServices] IValidator<AddPaymentRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        var sale = await LoadSaleAsync(context, id, cancellationToken);

        if (request.RequestId is { } requestId && sale.Payments.Any(p => p.RequestId == requestId))
        {
            return TypedResults.Ok(SaleMapper.ToDto(sale));
        }

        EnsureNotCancelled(sale);
        RegisterPayment(sale, request, "amount");
        LoyaltyProgram.Settle(sale, await context.StoreSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken));
        await context.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(SaleMapper.ToDto(sale));
    }

    private static async Task<IResult> VoidPayment(
        [FromRoute] int id,
        [FromRoute] int paymentId,
        [FromBody] VoidPaymentRequest request,
        [FromServices] IValidator<VoidPaymentRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        var sale = await LoadSaleAsync(context, id, cancellationToken);
        var payment = sale.Payments.FirstOrDefault(p => p.Id == paymentId) ?? throw new NotFoundException("Abono", paymentId);

        EnsureNotCancelled(sale);
        if (payment.VoidedAt is not null)
        {
            throw new ValidationException("payment", "Este abono ya está anulado.");
        }

        if (sale.Customer is null)
        {
            throw new ValidationException("payment", "La venta no tiene cliente y quedaría con saldo pendiente. Anula la venta y regístrala de nuevo.");
        }

        payment.VoidedAt = DateTime.UtcNow;
        payment.VoidReason = request.Reason.Trim();
        sale.PaidAmount -= payment.Amount;
        LoyaltyProgram.Settle(sale, settings: null);
        await context.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(SaleMapper.ToDto(sale));
    }

    private static async Task<IResult> CancelSale(
        [FromRoute] int id,
        [FromBody] CancelSaleRequest request,
        [FromServices] IValidator<CancelSaleRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        var sale = await LoadSaleAsync(context, id, cancellationToken);

        EnsureNotCancelled(sale);
        if (sale.PaidAmount > 0 && request.RefundPayments is null)
        {
            throw new ValidationException("refundPayments", "La venta tiene abonos: indica si se devolvió el dinero.");
        }

        sale.CancelledAt = DateTime.UtcNow;
        sale.CancelReason = request.Reason.Trim();
        sale.RefundedAmount = request.RefundPayments == true ? sale.PaidAmount : 0;

        await ReturnStockAsync(context, sale, cancellationToken);
        LoyaltyProgram.Settle(sale, settings: null);
        if (sale.Customer is not null)
        {
            sale.Customer.Stamps += sale.StampsSpent;
        }

        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.Ok(SaleMapper.ToDto(sale));
    }

    private static async Task<IResult> GetReceivables(
        [AsParameters] PageParams paging,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var pending = context.Sales.AsNoTracking().Where(HasBalance);
        var totalBalance = await pending.SumAsync(s => s.Total - s.PaidAmount, cancellationToken);
        var totalCount = await pending.Select(s => s.CustomerId).Distinct().CountAsync(cancellationToken);

        var items = await pending
            .GroupBy(s => new { s.Customer!.Id, s.Customer.Name, s.Customer.Phone })
            .Select(g => new
            {
                g.Key.Id,
                g.Key.Name,
                g.Key.Phone,
                Count = g.Count(),
                Balance = g.Sum(s => s.Total - s.PaidAmount),
                Oldest = g.Min(s => s.SoldAt)
            })
            .OrderBy(r => r.Oldest)
            .ThenBy(r => r.Id)
            .Skip(paging.Offset)
            .Take(paging.SafePageSize)
            .ToListAsync(cancellationToken);

        var customers = items.Select(r => new ReceivableDto(r.Id, r.Name, r.Phone, r.Count, r.Balance, r.Oldest)).ToList();
        return TypedResults.Ok(new ReceivablesDto(
            totalBalance,
            new PaginatedResponse<ReceivableDto>(customers, totalCount, paging.SafePage, paging.SafePageSize)));
    }

    private static readonly Expression<Func<Sale, bool>> HasBalance = s => s.CancelledAt == null && s.PaidAmount < s.Total;

    private static IQueryable<Sale> SalesWithDetails(IAppDbContext context) =>
        context.Sales.Include(s => s.Customer).Include(s => s.Items).Include(s => s.Payments).AsSplitQuery();

    private static async Task<Sale> LoadSaleAsync(IAppDbContext context, int id, CancellationToken cancellationToken) =>
        await SalesWithDetails(context).FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
        ?? throw new NotFoundException("Venta", id);

    private static void EnsureNotCancelled(Sale sale)
    {
        if (sale.CancelledAt is not null)
        {
            throw new ValidationException("sale", "Esta venta está anulada.");
        }
    }

    private static async Task<Customer?> ResolveCustomerAsync(IAppDbContext context, CreateSaleRequest request, CancellationToken cancellationToken)
    {
        if (request.CustomerId is { } id)
        {
            return await context.Customers.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
                ?? throw new ValidationException("customerId", "El cliente seleccionado no existe.");
        }

        if (request.Customer is not { } input)
        {
            return null;
        }

        var phone = PhoneNumber.Normalize(input.Phone);
        var known = phone is null ? null : await context.Customers.FirstOrDefaultAsync(c => c.Phone == phone, cancellationToken);
        return known ?? new Customer { Name = input.Name.Trim(), Phone = phone };
    }

    private static async Task AddItemsAsync(IAppDbContext context, Sale sale, List<SaleItemInput> inputs, CancellationToken cancellationToken)
    {
        var productIds = inputs.Where(i => i.ProductId is not null).Select(i => i.ProductId!.Value).Distinct().ToList();
        var products = await context.Products
            .Include(p => p.Sizes)
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, cancellationToken);
        var today = StoreClock.Today;

        for (var i = 0; i < inputs.Count; i++)
        {
            var input = inputs[i];
            var path = $"items[{i}]";
            var item = input.Kind == SaleItemKind.Shein
                ? new SaleItem
                {
                    Description = input.Description!.Trim(),
                    SizeLabel = StockLedger.NormalizeLabel(input.Size),
                    RegularPrice = input.UnitPrice!.Value,
                    UnitPrice = input.UnitPrice.Value,
                    UnitCost = input.UnitCost
                }
                : TakeFromStock(context, sale, products.GetValueOrDefault(input.ProductId!.Value), input, path, today);

            item.Kind = input.Kind;
            item.Quantity = input.Quantity;
            var gross = item.UnitPrice * item.Quantity;
            item.DiscountAmount = Discount(gross, input.DiscountPercentage, input.DiscountAmount, $"{path}.discountAmount");
            item.Total = gross - item.DiscountAmount;
            sale.Items.Add(item);
        }
    }

    private static SaleItem TakeFromStock(IAppDbContext context, Sale sale, Product? product, SaleItemInput input, string path, DateOnly today)
    {
        if (product is null)
        {
            throw new ValidationException($"{path}.productId", "La prenda seleccionada no existe.");
        }

        var size = StockLedger.ResolveSize(product, input.Size, $"{path}.size");
        var available = StockLedger.QuantityOf(product, size);
        if (available < input.Quantity)
        {
            var name = size is null ? product.Name : $"{product.Name}, talla {size.Label}";
            throw new ValidationException($"{path}.quantity", available == 0 ? $"'{name}' está agotada." : $"Solo quedan {available} de '{name}'.");
        }

        if (available is { } current)
        {
            StockLedger.Set(context, product, size, current - input.Quantity, StockMovementType.Venta, $"{path}.quantity", sale);
        }

        return new SaleItem
        {
            Product = product,
            Description = product.Name,
            SizeLabel = size?.Label,
            RegularPrice = product.Price,
            UnitPrice = product.CurrentPrice(today),
            UnitCost = product.Cost,
            StockDeducted = available is not null
        };
    }

    private static async Task ReturnStockAsync(IAppDbContext context, Sale sale, CancellationToken cancellationToken)
    {
        var items = sale.Items.Where(i => i is { StockDeducted: true, ProductId: not null }).ToList();
        var productIds = items.Select(i => i.ProductId!.Value).Distinct().ToList();
        var products = await context.Products
            .Include(p => p.Sizes)
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        foreach (var item in items)
        {
            if (!products.TryGetValue(item.ProductId!.Value, out var product))
            {
                continue; // La prenda se borró del catálogo
            }

            ProductSize? size = null;
            if (item.SizeLabel is not null)
            {
                size = product.Sizes.FirstOrDefault(s => s.Label == item.SizeLabel);
                if (size is null)
                {
                    // La talla se quitó del catálogo después de venderla: vuelve con la prenda devuelta
                    size = new ProductSize { Label = item.SizeLabel };
                    product.Sizes.Add(size);
                }
            }
            else if (product.Sizes.Count > 0)
            {
                continue; // La prenda pasó a usar tallas y no se sabe a cuál pertenece: se ajusta con un conteo
            }

            var current = StockLedger.QuantityOf(product, size) ?? 0;
            StockLedger.Set(context, product, size, current + item.Quantity, StockMovementType.Anulacion, "items", sale);
        }
    }

    private static decimal Discount(decimal amount, decimal? percentage, decimal? fixedAmount, string property)
    {
        var discount = percentage is { } p ? Money.Percentage(amount, p) : fixedAmount ?? 0;
        return discount <= amount
            ? discount
            : throw new ValidationException(property, $"El descuento no puede superar RD${amount:N2}.");
    }

    private static decimal RedeemReward(Sale sale, StoreSettings? settings)
    {
        if (sale.Customer is not { } customer || !LoyaltyProgram.CanRedeem(customer, settings))
        {
            throw new ValidationException("redeemReward", "El cliente no tiene una tarjeta de fidelidad completa.");
        }

        sale.StampsSpent = settings!.LoyaltyStampsRequired;
        customer.Stamps -= sale.StampsSpent;
        return Money.Percentage(sale.Subtotal, settings.LoyaltyRewardPercentage);
    }

    private static void RegisterPayment(Sale sale, AddPaymentRequest request, string property)
    {
        if (request.Amount > sale.Balance)
        {
            throw new ValidationException(property, sale.Balance == 0
                ? "La venta ya está pagada."
                : $"El abono supera lo que falta por pagar (RD${sale.Balance:N2}).");
        }

        sale.Payments.Add(new SalePayment
        {
            RequestId = request.RequestId,
            Amount = request.Amount,
            Method = request.Method,
            PaidAt = request.PaidAt?.UtcDateTime ?? DateTime.UtcNow
        });
        sale.PaidAmount += request.Amount;
    }
}
