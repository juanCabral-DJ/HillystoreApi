using HillyStore.Application.Common.Interfaces;
using HillyStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HillyStore.Application.Finance;

/// <summary>Convierte en gastos los gastos fijos que ya vencieron, incluidos los meses en que la API estuvo apagada.</summary>
public static class RecurringExpenseGenerator
{
    public static async Task<int> GenerateDueAsync(IAppDbContext context, DateOnly today, CancellationToken cancellationToken)
    {
        var due = await context.RecurringExpenses.Where(r => r.IsActive && r.NextDueOn <= today).ToListAsync(cancellationToken);
        var created = due.Sum(recurring => Generate(context, recurring, today));
        if (created > 0)
        {
            await context.SaveChangesAsync(cancellationToken);
        }

        return created;
    }

    /// <summary>Solo los añade al contexto: guarda quien llama.</summary>
    public static int Generate(IAppDbContext context, RecurringExpense recurring, DateOnly today)
    {
        var created = 0;
        while (recurring.IsActive && recurring.NextDueOn <= today)
        {
            context.Expenses.Add(new Expense
            {
                RecurringExpense = recurring,
                SpentOn = recurring.NextDueOn,
                Amount = recurring.Amount,
                Category = recurring.Category,
                Method = recurring.Method,
                Description = recurring.Description
            });
            recurring.NextDueOn = recurring.DueAfter(recurring.NextDueOn);
            created++;
        }

        return created;
    }
}
