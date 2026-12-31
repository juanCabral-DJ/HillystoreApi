namespace HillyStore.Application.DTOs;

public record UpsertCustomerRequest(string Name, string? Phone);

public record CustomerDto(
    int Id,
    string Name,
    string? Phone,
    int Stamps,
    int StampsRequired,
    bool RewardAvailable,
    decimal Balance,
    DateTime CreatedAt
);

public record CustomerFilterParams(string? Search = null, int Page = 1, int PageSize = 20);

/// <param name="MinPurchase">Total mínimo de una venta para ganar un sello; 0 = sin mínimo.</param>
public record LoyaltySettingsDto(bool Enabled, int StampsRequired, decimal MinPurchase, int RewardPercentage);
