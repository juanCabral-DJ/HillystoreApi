using System.Linq.Expressions;
using HillyStore.Application.Common.Exceptions;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Domain.Entities;
using HillyStore.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HillyStore.Application.Sales;

public static class SaleExtensions
{
    public static readonly Expression<Func<Sale, bool>> HasBalance = s => s.CancelledAt == null && s.PaidAmount < s.Total;

    /// <summary>Todo lo que necesita SaleMapper.</summary>
    public static IQueryable<Sale> WithDetails(this IQueryable<Sale> sales) => sales
        .Include(s => s.Customer)
        .Include(s => s.Items).ThenInclude(i => i.SheinOrder)
        .Include(s => s.Payments)
        .Include(s => s.Refunds)
        .Include(s => s.Returns).ThenInclude(r => r.Items);

    public static async Task<Sale> LoadSaleAsync(this IAppDbContext context, int id, CancellationToken cancellationToken) =>
        await context.Sales.WithDetails().FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
        ?? throw new NotFoundException("Venta", id);

    /// <summary>Registra dinero devuelto al cliente.</summary>
    public static void Refund(this Sale sale, decimal amount, PaymentMethod? method)
    {
        sale.Refunds.Add(new SaleRefund
        {
            Amount = amount,
            Method = method ?? throw new ValidationException("refundMethod", $"Hay que devolver RD${amount:N2}: indica si fue en efectivo o por transferencia.")
        });
        sale.PaidAmount -= amount;
        sale.RefundedAmount += amount;
    }

    public static void EnsureNotCancelled(this Sale sale)
    {
        if (sale.CancelledAt is not null)
        {
            throw new ValidationException("sale", "Esta venta está anulada.");
        }
    }
}
