using HillyStore.Application.Common.Interfaces;
using HillyStore.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HillyStore.Application.Orders;

/// <summary>Borra los pedidos que no llegaron a venta: no se guardan datos personales sin necesidad.</summary>
public static class WebOrderCleanup
{
    public static readonly TimeSpan Retention = TimeSpan.FromDays(30);
    private const int BatchSize = 500;

    public static async Task<int> DeleteOldAsync(IAppDbContext context, DateTime now, CancellationToken cancellationToken)
    {
        var limit = now - Retention;
        var old = await context.WebOrders.Include(o => o.Items)
            .Where(o => o.Status != WebOrderStatus.Confirmado && o.CreatedAt < limit)
            .OrderBy(o => o.Id)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);
        if (old.Count > 0)
        {
            context.WebOrders.RemoveRange(old);
            await context.SaveChangesAsync(cancellationToken);
        }

        return old.Count;
    }
}
