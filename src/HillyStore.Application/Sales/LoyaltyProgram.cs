using HillyStore.Domain.Entities;

namespace HillyStore.Application.Sales;

/// <summary>Tarjeta de fidelidad: un sello por cada venta pagada por completo.</summary>
public static class LoyaltyProgram
{
    public static bool CanRedeem(Customer customer, StoreSettings? settings) =>
        settings is { LoyaltyEnabled: true } && customer.Stamps >= settings.LoyaltyStampsRequired;

    /// <summary>Da o retira el sello según el estado actual de la venta. Llamar tras cambiar abonos, devolver o anular.</summary>
    public static void Settle(Sale sale, StoreSettings? settings)
    {
        if (sale.Customer is not { } customer)
        {
            return;
        }

        var fullyPaid = sale.CancelledAt is null && sale.Total > 0 && sale.PaidAmount >= sale.Total;
        var belowMinimumAfterReturn = sale.ReturnedAmount > 0 && sale.Total < (settings?.LoyaltyMinPurchase ?? 0);
        if (!fullyPaid || belowMinimumAfterReturn)
        {
            // Si el sello ya se canjeó, la tarjeta queda en cero, no en negativo
            customer.Stamps = Math.Max(0, customer.Stamps - sale.StampsEarned);
            sale.StampsEarned = 0;
        }
        else if (sale.StampsEarned == 0 && settings is { LoyaltyEnabled: true } && sale.Total >= settings.LoyaltyMinPurchase)
        {
            customer.Stamps++;
            sale.StampsEarned = 1;
        }
    }
}
