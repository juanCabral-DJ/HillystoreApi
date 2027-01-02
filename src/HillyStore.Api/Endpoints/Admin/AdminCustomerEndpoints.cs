using System.Linq.Expressions;
using HillyStore.Application.Common;
using HillyStore.Application.Common.Text;
using FluentValidation;
using HillyStore.Application.Common.Exceptions;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.Common.Models;
using HillyStore.Application.DTOs;
using HillyStore.Application.Sales;
using HillyStore.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ValidationException = HillyStore.Application.Common.Exceptions.ValidationException;

namespace HillyStore.Api.Endpoints.Admin;

public static class AdminCustomerEndpoints
{
    private const int OverdueDays = 60;

    public static RouteGroupBuilder MapAdminCustomerEndpoints(this RouteGroupBuilder group)
    {
        var customers = group.MapGroup("/customers").WithTags("Admin - Clientes y Fidelidad");

        customers.MapGet("/", GetCustomers)
            .WithName("GetCustomers")
            .WithSummary("Clientes con su saldo y su tarjeta de fidelidad")
            .Produces<PaginatedResponse<CustomerDto>>();

        customers.MapGet("/summary", GetSummary)
            .WithName("GetCustomerSummary")
            .WithSummary("Cuánto deben los clientes y cuántos completaron su tarjeta")
            .Produces<CustomerSummaryDto>();

        customers.MapGet("/{id:int}", GetCustomer)
            .WithName("GetCustomer")
            .WithSummary("Un cliente con su saldo y su tarjeta")
            .Produces<CustomerDto>();

        customers.MapPost("/", CreateCustomer)
            .WithName("CreateCustomer")
            .WithSummary("Registrar un cliente")
            .Produces<CustomerDto>(StatusCodes.Status201Created);

        customers.MapPut("/{id:int}", UpdateCustomer)
            .WithName("UpdateCustomer")
            .WithSummary("Editar nombre y teléfono de un cliente")
            .Produces<CustomerDto>();

        var loyalty = group.MapGroup("/loyalty/settings").WithTags("Admin - Clientes y Fidelidad");

        loyalty.MapGet("/", GetLoyaltySettings)
            .WithName("GetLoyaltySettings")
            .WithSummary("Reglas de la tarjeta de fidelidad")
            .Produces<LoyaltySettingsDto>();

        loyalty.MapPut("/", UpdateLoyaltySettings)
            .WithName("UpdateLoyaltySettings")
            .WithSummary("Cambiar las reglas de la tarjeta de fidelidad")
            .Produces<LoyaltySettingsDto>();

        return group;
    }

    private static async Task<IResult> GetCustomers(
        [AsParameters] CustomerFilterParams filters,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var settings = await LoadSettingsAsync(context, cancellationToken);
        var query = context.Customers.AsNoTracking();
        query = filters.Filter switch
        {
            CustomerFilter.Deben => query.Where(c => c.Sales.AsQueryable().Any(SaleExtensions.HasBalance)),
            CustomerFilter.TarjetaCompleta => query.Where(HasCompletedCard(settings)),
            _ => query
        };

        if (!string.IsNullOrWhiteSpace(filters.Search))
        {
            var search = filters.Search.Trim().ToLower();
            var digits = string.Concat(search.Where(char.IsAsciiDigit));
            query = digits.Length > 0
                ? query.Where(c => c.Name.ToLower().Contains(search) || (c.Phone != null && c.Phone.Contains(digits)))
                : query.Where(c => c.Name.ToLower().Contains(search));
        }

        var paging = new PageParams(filters.Page, filters.PageSize);
        var totalCount = await query.CountAsync(cancellationToken);
        var ordered = filters.Filter == CustomerFilter.Deben
            ? query.OrderBy(c => c.Sales.AsQueryable().Where(SaleExtensions.HasBalance).Min(s => s.SoldAt)).ThenBy(c => c.Name)
            : query.OrderBy(c => c.Name);
        var items = await ordered
            .ThenBy(c => c.Id)
            .Skip(paging.Offset)
            .Take(paging.SafePageSize)
            .Select(ToDto(settings))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(new PaginatedResponse<CustomerDto>(items, totalCount, paging.SafePage, paging.SafePageSize));
    }

    private static async Task<IResult> GetSummary([FromServices] IAppDbContext context, CancellationToken cancellationToken)
    {
        var overdueBefore = StoreClock.StartOfDayUtc(StoreClock.Today.AddDays(-OverdueDays));
        var debts = context.Sales.AsNoTracking().Where(SaleExtensions.HasBalance);
        var overdue = debts.Where(s => s.SoldAt < overdueBefore);
        var settings = await LoadSettingsAsync(context, cancellationToken);

        return TypedResults.Ok(new CustomerSummaryDto(
            await debts.SumAsync(s => s.Total - s.PaidAmount, cancellationToken),
            await debts.Select(s => s.CustomerId).Distinct().CountAsync(cancellationToken),
            await overdue.SumAsync(s => s.Total - s.PaidAmount, cancellationToken),
            await overdue.Select(s => s.CustomerId).Distinct().CountAsync(cancellationToken),
            await context.Customers.CountAsync(HasCompletedCard(settings), cancellationToken)));
    }

    private static async Task<IResult> GetCustomer(
        [FromRoute] int id,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await FindDtoAsync(context, id, cancellationToken));

    private static async Task<IResult> CreateCustomer(
        [FromBody] UpsertCustomerRequest request,
        [FromServices] IValidator<UpsertCustomerRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        var phone = PhoneNumber.Normalize(request.Phone);
        await EnsurePhoneIsFreeAsync(context, phone, null, cancellationToken);

        var customer = new Customer { Name = request.Name.Trim(), Phone = phone };
        context.Customers.Add(customer);
        await context.SaveChangesAsync(cancellationToken);

        return TypedResults.Created($"/api/admin/customers/{customer.Id}", await FindDtoAsync(context, customer.Id, cancellationToken));
    }

    private static async Task<IResult> UpdateCustomer(
        [FromRoute] int id,
        [FromBody] UpsertCustomerRequest request,
        [FromServices] IValidator<UpsertCustomerRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        var customer = await context.Customers.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException("Cliente", id);
        var phone = PhoneNumber.Normalize(request.Phone);
        await EnsurePhoneIsFreeAsync(context, phone, id, cancellationToken);

        customer.Name = request.Name.Trim();
        customer.Phone = phone;
        await context.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(await FindDtoAsync(context, id, cancellationToken));
    }

    private static async Task<IResult> GetLoyaltySettings(
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(ToLoyaltyDto(await LoadSettingsAsync(context, cancellationToken) ?? new StoreSettings()));

    private static async Task<IResult> UpdateLoyaltySettings(
        [FromBody] LoyaltySettingsDto request,
        [FromServices] IValidator<LoyaltySettingsDto> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        var settings = await context.StoreSettings.FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("No hay ajustes de la tienda. Guárdalos primero en Ajustes.");

        settings.LoyaltyEnabled = request.Enabled;
        settings.LoyaltyStampsRequired = request.StampsRequired;
        settings.LoyaltyMinPurchase = request.MinPurchase;
        settings.LoyaltyRewardPercentage = request.RewardPercentage;
        await context.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(request);
    }

    private static LoyaltySettingsDto ToLoyaltyDto(StoreSettings s) =>
        new(s.LoyaltyEnabled, s.LoyaltyStampsRequired, s.LoyaltyMinPurchase, s.LoyaltyRewardPercentage);

    private static Task<StoreSettings?> LoadSettingsAsync(IAppDbContext context, CancellationToken cancellationToken) =>
        context.StoreSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);

    private static async Task<CustomerDto> FindDtoAsync(IAppDbContext context, int id, CancellationToken cancellationToken)
    {
        var settings = await LoadSettingsAsync(context, cancellationToken);
        return await context.Customers.AsNoTracking().Where(c => c.Id == id).Select(ToDto(settings)).FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Cliente", id);
    }

    /// <summary>Versión para consultas de LoyaltyProgram.CanRedeem.</summary>
    private static Expression<Func<Customer, bool>> HasCompletedCard(StoreSettings? settings)
    {
        var (enabled, required) = (settings?.LoyaltyEnabled ?? false, settings?.LoyaltyStampsRequired ?? 0);
        return c => enabled && c.Stamps >= required;
    }

    private static Expression<Func<Customer, CustomerDto>> ToDto(StoreSettings? settings)
    {
        var (enabled, required) = (settings?.LoyaltyEnabled ?? false, settings?.LoyaltyStampsRequired ?? 0);
        return c => new CustomerDto(
            c.Id, c.Name, c.Phone, c.Stamps, required, enabled && c.Stamps >= required,
            c.Sales.Where(s => s.CancelledAt == null).Sum(s => s.Total - s.PaidAmount), c.CreatedAt,
            c.Sales.AsQueryable().Where(SaleExtensions.HasBalance).Min(s => (DateTime?)s.SoldAt));
    }

    private static async Task EnsurePhoneIsFreeAsync(IAppDbContext context, string? phone, int? ownId, CancellationToken cancellationToken)
    {
        if (phone is not null && await context.Customers.AnyAsync(c => c.Phone == phone && c.Id != ownId, cancellationToken))
        {
            throw new ValidationException("phone", "Ya hay un cliente con ese teléfono.");
        }
    }
}
