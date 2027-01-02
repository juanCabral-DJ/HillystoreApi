namespace HillyStore.Application.DTOs;

public record UpsertCustomerRequest(string Name, string? Phone);

/// <param name="OldestDebtAt">Fecha de la venta sin pagar más antigua; null si no debe.</param>
public record CustomerDto(
    int Id,
    string Name,
    string? Phone,
    int Stamps,
    int StampsRequired,
    bool RewardAvailable,
    decimal Balance,
    DateTime CreatedAt,
    DateTime? OldestDebtAt
);

public enum CustomerFilter
{
    Deben,
    TarjetaCompleta
}

/// <param name="Filter">Deben: con saldo, la deuda más antigua primero. TarjetaCompleta: ya pueden canjearla.</param>
public record CustomerFilterParams(string? Search = null, CustomerFilter? Filter = null, int Page = 1, int PageSize = 20);

/// <param name="OverdueBalance">Deuda de ventas con más de 60 días.</param>
public record CustomerSummaryDto(decimal TotalBalance, int Debtors, decimal OverdueBalance, int OverdueDebtors, int CompletedCards);

/// <param name="MinPurchase">Total mínimo de una venta para ganar un sello; 0 = sin mínimo.</param>
public record LoyaltySettingsDto(bool Enabled, int StampsRequired, decimal MinPurchase, int RewardPercentage);
