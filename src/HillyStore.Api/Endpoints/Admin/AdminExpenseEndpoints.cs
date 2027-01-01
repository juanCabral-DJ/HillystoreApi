using FluentValidation;
using HillyStore.Application.Common;
using HillyStore.Application.Common.Exceptions;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.Common.Models;
using HillyStore.Application.DTOs;
using HillyStore.Application.Finance;
using HillyStore.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ValidationException = HillyStore.Application.Common.Exceptions.ValidationException;

namespace HillyStore.Api.Endpoints.Admin;

public static class AdminExpenseEndpoints
{
    public static RouteGroupBuilder MapAdminExpenseEndpoints(this RouteGroupBuilder group)
    {
        var expenses = group.MapGroup("/expenses").WithTags("Admin - Gastos");

        expenses.MapGet("/", GetExpenses)
            .WithName("GetExpenses")
            .WithSummary("Gastos con filtros por fecha y categoría")
            .Produces<ExpensesDto>();

        expenses.MapPost("/", CreateExpense)
            .WithName("CreateExpense")
            .WithSummary("Registrar un gasto. La compra de mercancía va en el inventario, no aquí")
            .Produces<ExpenseDto>(StatusCodes.Status201Created);

        expenses.MapPut("/{id:int}", UpdateExpense)
            .WithName("UpdateExpense")
            .WithSummary("Corregir un gasto")
            .Produces<ExpenseDto>();

        expenses.MapPost("/{id:int}/void", VoidExpense)
            .WithName("VoidExpense")
            .WithSummary("Anular un gasto: deja de contar, pero se conserva")
            .Produces<ExpenseDto>();

        var recurring = group.MapGroup("/recurring-expenses").WithTags("Admin - Gastos");

        recurring.MapGet("/", GetRecurring)
            .WithName("GetRecurringExpenses")
            .WithSummary("Gastos fijos mensuales")
            .Produces<IReadOnlyList<RecurringExpenseDto>>();

        recurring.MapPost("/", CreateRecurring)
            .WithName("CreateRecurringExpense")
            .WithSummary("Crear un gasto fijo: se registra solo cada mes")
            .Produces<RecurringExpenseDto>(StatusCodes.Status201Created);

        recurring.MapPut("/{id:int}", UpdateRecurring)
            .WithName("UpdateRecurringExpense")
            .WithSummary("Cambiar, pausar o reactivar un gasto fijo")
            .Produces<RecurringExpenseDto>();

        recurring.MapDelete("/{id:int}", DeleteRecurring)
            .WithName("DeleteRecurringExpense")
            .WithSummary("Eliminar un gasto fijo; los gastos ya registrados se conservan");

        return group;
    }

    private static async Task<IResult> GetExpenses(
        [AsParameters] ExpenseFilterParams filters,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        var query = context.Expenses.AsNoTracking();
        if (filters.From is { } from)
        {
            query = query.Where(e => e.SpentOn >= from);
        }

        if (filters.To is { } to)
        {
            query = query.Where(e => e.SpentOn <= to);
        }

        if (filters.Category is { } category)
        {
            query = query.Where(e => e.Category == category);
        }

        var paging = new PageParams(filters.Page, filters.PageSize);
        var totalAmount = await query.Where(e => e.VoidedAt == null).SumAsync(e => e.Amount, cancellationToken);
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(e => e.SpentOn)
            .ThenByDescending(e => e.Id)
            .Skip(paging.Offset)
            .Take(paging.SafePageSize)
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(new ExpensesDto(
            totalAmount,
            new PaginatedResponse<ExpenseDto>(items.Select(ToDto).ToList(), totalCount, paging.SafePage, paging.SafePageSize)));
    }

    private static async Task<IResult> CreateExpense(
        [FromBody] UpsertExpenseRequest request,
        [FromServices] IValidator<UpsertExpenseRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        if (request.RequestId is { } requestId
            && await context.Expenses.AsNoTracking().FirstOrDefaultAsync(e => e.RequestId == requestId, cancellationToken) is { } existing)
        {
            return TypedResults.Ok(ToDto(existing));
        }

        var expense = new Expense { RequestId = request.RequestId, SpentOn = StoreClock.Today };
        Apply(expense, request);
        context.Expenses.Add(expense);
        await context.SaveChangesAsync(cancellationToken);

        return TypedResults.Created($"/api/admin/expenses/{expense.Id}", ToDto(expense));
    }

    private static async Task<IResult> UpdateExpense(
        [FromRoute] int id,
        [FromBody] UpsertExpenseRequest request,
        [FromServices] IValidator<UpsertExpenseRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        var expense = await LoadActiveAsync(context, id, cancellationToken);
        Apply(expense, request);
        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.Ok(ToDto(expense));
    }

    private static async Task<IResult> VoidExpense(
        [FromRoute] int id,
        [FromBody] VoidExpenseRequest request,
        [FromServices] IValidator<VoidExpenseRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        var expense = await LoadActiveAsync(context, id, cancellationToken);
        expense.VoidedAt = DateTime.UtcNow;
        expense.VoidReason = request.Reason.Trim();
        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.Ok(ToDto(expense));
    }

    private static async Task<IResult> GetRecurring([FromServices] IAppDbContext context, CancellationToken cancellationToken)
    {
        var items = await context.RecurringExpenses.AsNoTracking()
            .OrderByDescending(r => r.IsActive)
            .ThenBy(r => r.NextDueOn)
            .ThenBy(r => r.Id)
            .ToListAsync(cancellationToken);
        return TypedResults.Ok(items.Select(ToDto).ToList());
    }

    private static async Task<IResult> CreateRecurring(
        [FromBody] UpsertRecurringExpenseRequest request,
        [FromServices] IValidator<UpsertRecurringExpenseRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        var recurring = new RecurringExpense();
        Apply(recurring, request);
        recurring.NextDueOn = recurring.FirstDueFrom(request.StartsOn ?? StoreClock.Today);

        context.RecurringExpenses.Add(recurring);
        RecurringExpenseGenerator.Generate(context, recurring, StoreClock.Today);
        await context.SaveChangesAsync(cancellationToken);

        return TypedResults.Created($"/api/admin/recurring-expenses/{recurring.Id}", ToDto(recurring));
    }

    private static async Task<IResult> UpdateRecurring(
        [FromRoute] int id,
        [FromBody] UpsertRecurringExpenseRequest request,
        [FromServices] IValidator<UpsertRecurringExpenseRequest> validator,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        await validator.EnsureValidAsync(request, cancellationToken);
        var recurring = await LoadRecurringAsync(context, id, cancellationToken);
        var reschedule = recurring.DayOfMonth != request.DayOfMonth || (request.IsActive && !recurring.IsActive);
        Apply(recurring, request);

        if (reschedule || request.StartsOn is not null)
        {
            recurring.NextDueOn = await NextPendingDateAsync(context, recurring, request.StartsOn, cancellationToken);
        }

        RecurringExpenseGenerator.Generate(context, recurring, StoreClock.Today);
        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.Ok(ToDto(recurring));
    }

    /// <summary>Nunca repite un mes ya registrado, ni recupera los meses en que estuvo en pausa.</summary>
    private static async Task<DateOnly> NextPendingDateAsync(IAppDbContext context, RecurringExpense recurring, DateOnly? startsOn, CancellationToken cancellationToken)
    {
        var next = recurring.FirstDueFrom(startsOn ?? StoreClock.Today);
        var last = await context.Expenses.Where(e => e.RecurringExpenseId == recurring.Id).MaxAsync(e => (DateOnly?)e.SpentOn, cancellationToken);
        if (last is { } spentOn)
        {
            var followingMonth = new DateOnly(spentOn.Year, spentOn.Month, 1).AddMonths(1);
            next = next < followingMonth ? recurring.FirstDueFrom(followingMonth) : next;
        }

        return next;
    }

    private static async Task<IResult> DeleteRecurring(
        [FromRoute] int id,
        [FromServices] IAppDbContext context,
        CancellationToken cancellationToken)
    {
        context.RecurringExpenses.Remove(await LoadRecurringAsync(context, id, cancellationToken));
        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.NoContent();
    }

    private static async Task<Expense> LoadActiveAsync(IAppDbContext context, int id, CancellationToken cancellationToken)
    {
        var expense = await context.Expenses.FirstOrDefaultAsync(e => e.Id == id, cancellationToken) ?? throw new NotFoundException("Gasto", id);
        return expense.VoidedAt is null ? expense : throw new ValidationException("expense", "Este gasto está anulado.");
    }

    private static async Task<RecurringExpense> LoadRecurringAsync(IAppDbContext context, int id, CancellationToken cancellationToken) =>
        await context.RecurringExpenses.FirstOrDefaultAsync(r => r.Id == id, cancellationToken) ?? throw new NotFoundException("Gasto fijo", id);

    private static void Apply(Expense expense, UpsertExpenseRequest request)
    {
        expense.Amount = request.Amount;
        expense.Category = request.Category;
        expense.Method = request.Method;
        expense.SpentOn = request.SpentOn ?? expense.SpentOn;
        expense.Description = CleanText(request.Description);
    }

    private static void Apply(RecurringExpense recurring, UpsertRecurringExpenseRequest request)
    {
        recurring.Amount = request.Amount;
        recurring.Category = request.Category;
        recurring.Method = request.Method;
        recurring.Description = CleanText(request.Description);
        recurring.DayOfMonth = request.DayOfMonth;
        recurring.IsActive = request.IsActive;
    }

    private static string? CleanText(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static ExpenseDto ToDto(Expense e) =>
        new(e.Id, e.SpentOn, e.Amount, e.Category, e.Method, e.Description, e.RecurringExpenseId, e.VoidedAt, e.VoidReason);

    private static RecurringExpenseDto ToDto(RecurringExpense r) =>
        new(r.Id, r.Amount, r.Category, r.Method, r.Description, r.DayOfMonth, r.NextDueOn, r.IsActive);
}
