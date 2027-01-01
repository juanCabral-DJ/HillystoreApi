using FluentValidation;
using HillyStore.Application.Cash;
using HillyStore.Application.Common.Exceptions;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.Common.Models;
using HillyStore.Application.DTOs;
using HillyStore.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ValidationException = HillyStore.Application.Common.Exceptions.ValidationException;

namespace HillyStore.Api.Endpoints.Admin;

public static class AdminCashEndpoints
{
    public static RouteGroupBuilder MapAdminCashEndpoints(this RouteGroupBuilder group)
    {
        var cash = group.MapGroup("/cash").WithTags("Admin - Caja");

        cash.MapGet("/", GetStatus)
            .WithName("GetCashStatus")
            .WithSummary("Efectivo que debe haber ahora en la caja")
            .Produces<CashStatusDto>();

        cash.MapPost("/movements", CreateMovement)
            .WithName("CreateCashMovement")
            .WithSummary("Efectivo que entra o sale sin ser venta ni gasto: retiros, cambio, compra de mercancía")
            .Produces<CashMovementDto>(StatusCodes.Status201Created);

        cash.MapPost("/movements/{id:int}/void", VoidMovement)
            .WithName("VoidCashMovement")
            .WithSummary("Anular un movimiento que aún no entró en un cierre");

        cash.MapGet("/closings", GetClosings)
            .WithName("GetCashClosings")
            .WithSummary("Cierres de caja, del más reciente al más antiguo")
            .Produces<PaginatedResponse<CashClosingDto>>();

        cash.MapPost("/closings", Close)
            .WithName("CloseCash")
            .WithSummary("Cerrar la caja: compara lo contado con lo esperado")
            .Produces<CashClosingDto>(StatusCodes.Status201Created)
            .Produces<ApiError>(StatusCodes.Status409Conflict);

        cash.MapPost("/closings/{id:int}/void", VoidClosing)
            .WithName("VoidCashClosing")
            .WithSummary("Anular el último cierre para repetirlo")
            .Produces<CashClosingDto>();

        return group;
    }

    private static async Task<IResult> GetStatus([FromServices] IAppDbContext context, CancellationToken cancellationToken)
    {
        var last = await CashLedger.LastClosingAsync(context, cancellationToken);
        return TypedResults.Ok(await CashLedger.StatusAsync(context, last, DateTime.UtcNow, opening: 0, cancellationToken));
    }

    private static async Task<IResult> CreateMovement(
        [FromBody] CreateCashMovementRequest request,
        [FromServices] IValidator<CreateCashMovementRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        if (request.RequestId is { } requestId
            && await context.CashMovements.AsNoTracking().FirstOrDefaultAsync(m => m.RequestId == requestId, cancellationToken) is { } existing)
        {
            return TypedResults.Ok(CashLedger.ToDto(existing));
        }

        var movement = new CashMovement { RequestId = request.RequestId, Type = request.Type, Amount = request.Amount, Reason = request.Reason.Trim() };
        context.CashMovements.Add(movement);
        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.Created((string?)null, CashLedger.ToDto(movement));
    }

    private static async Task<IResult> VoidMovement([FromRoute] int id, [FromServices] IAppDbContext context, CancellationToken cancellationToken)
    {
        var movement = await context.CashMovements.FirstOrDefaultAsync(m => m.Id == id, cancellationToken) ?? throw new NotFoundException("Movimiento de caja", id);
        var last = await CashLedger.LastClosingAsync(context, cancellationToken);
        if (movement.VoidedAt is not null || movement.CreatedAt <= last?.ClosedAt)
        {
            throw new ValidationException("movement", movement.VoidedAt is not null
                ? "Este movimiento ya está anulado."
                : "Este movimiento ya entró en un cierre. Anula el cierre o registra el movimiento contrario.");
        }

        movement.VoidedAt = DateTime.UtcNow;
        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> GetClosings([AsParameters] PageParams paging, [FromServices] IAppDbContext context, CancellationToken cancellationToken)
    {
        var totalCount = await context.CashClosings.CountAsync(cancellationToken);
        var items = await context.CashClosings.AsNoTracking()
            .OrderByDescending(c => c.Id)
            .Skip(paging.Offset)
            .Take(paging.SafePageSize)
            .ToListAsync(cancellationToken);
        return TypedResults.Ok(new PaginatedResponse<CashClosingDto>(items.Select(ToDto).ToList(), totalCount, paging.SafePage, paging.SafePageSize));
    }

    private static async Task<IResult> Close(
        [FromBody] CloseCashRequest request,
        [FromServices] IValidator<CloseCashRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        if (request.RequestId is { } requestId
            && await context.CashClosings.AsNoTracking().FirstOrDefaultAsync(c => c.RequestId == requestId, cancellationToken) is { } existing)
        {
            return TypedResults.Ok(ToDto(existing));
        }

        var last = await CashLedger.LastClosingAsync(context, cancellationToken);
        if (last is null == request.OpeningAmount is null)
        {
            throw new ValidationException("openingAmount", last is null
                ? "Es el primer cierre: indica con cuánto efectivo empezó el día."
                : "La caja empieza con lo que quedó en el cierre anterior; no se indica.");
        }

        var now = DateTime.UtcNow;
        var status = await CashLedger.StatusAsync(context, last, now, request.OpeningAmount ?? 0, cancellationToken);
        var closing = new CashClosing
        {
            RequestId = request.RequestId,
            OpenedAt = status.Since,
            ClosedAt = now,
            OpeningAmount = status.Opening,
            Payments = status.Payments,
            Refunds = status.Refunds,
            Expenses = status.Expenses,
            Deposits = status.Deposits,
            Withdrawals = status.Withdrawals,
            ExpectedAmount = status.Expected,
            CountedAmount = request.CountedAmount!.Value,
            TakenAmount = request.TakenAmount,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim()
        };
        context.CashClosings.Add(closing);
        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.Created((string?)null, ToDto(closing));
    }

    private static async Task<IResult> VoidClosing(
        [FromRoute] int id,
        [FromBody] VoidCashClosingRequest request,
        [FromServices] IValidator<VoidCashClosingRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        var closing = await context.CashClosings.FirstOrDefaultAsync(c => c.Id == id, cancellationToken) ?? throw new NotFoundException("Cierre de caja", id);
        var last = await CashLedger.LastClosingAsync(context, cancellationToken);
        if (last?.Id != closing.Id)
        {
            throw new ValidationException("closing", "Solo se puede anular el último cierre.");
        }

        closing.VoidedAt = DateTime.UtcNow;
        closing.VoidReason = request.Reason.Trim();
        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.Ok(ToDto(closing));
    }

    private static CashClosingDto ToDto(CashClosing c) => new(
        c.Id, c.OpenedAt, c.ClosedAt, c.OpeningAmount, c.Payments, c.Refunds, c.Expenses, c.Deposits, c.Withdrawals,
        c.ExpectedAmount, c.CountedAmount, c.Difference, c.TakenAmount, c.LeftAmount, c.Notes, c.VoidedAt, c.VoidReason);
}
