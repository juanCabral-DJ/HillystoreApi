using HillyStore.Application.DTOs;
using HillyStore.Domain.Entities;

namespace HillyStore.Application.Sales;

/// <summary>Requiere cargar Customer, Items y Payments.</summary>
public static class SaleMapper
{
    public static SaleDto ToDto(Sale s) => new(
        s.Id,
        s.Status,
        s.CustomerId,
        s.Customer?.Name,
        s.Customer?.Phone,
        s.SoldAt,
        s.Subtotal,
        s.DiscountAmount,
        s.Total,
        s.PaidAmount,
        s.Balance,
        s.RefundedAmount,
        s.StampsEarned,
        s.StampsSpent,
        s.Notes,
        s.CancelledAt,
        s.CancelReason,
        s.Items.OrderBy(i => i.Id).Select(i => new SaleItemDto(
            i.Id, i.Kind, i.ProductId, i.Description, i.SizeLabel, i.Quantity,
            i.RegularPrice, i.UnitPrice, i.UnitCost, i.DiscountAmount, i.Total)).ToList(),
        s.Payments.OrderBy(p => p.PaidAt).ThenBy(p => p.Id).Select(p => new SalePaymentDto(
            p.Id, p.Amount, p.Method, p.PaidAt, p.VoidedAt, p.VoidReason)).ToList());
}
