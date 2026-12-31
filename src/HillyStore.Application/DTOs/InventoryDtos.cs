using HillyStore.Domain.Enums;

namespace HillyStore.Application.DTOs;

/// <param name="Size">Talla; null si la prenda no usa tallas.</param>
public record StockLineInput(string? Size, int Quantity);

/// <param name="Reason">Compra, DevolucionCliente, Encontrada u Otro.</param>
/// <param name="UnitCost">Solo en compras: pasa a ser el costo de la prenda.</param>
/// <param name="Note">Obligatoria si el motivo es Otro.</param>
public record AddStockRequest(List<StockLineInput> Lines, StockReason? Reason, decimal? UnitCost, string? Note);

/// <param name="Reason">Danada, Perdida, UsoPropio, Regalo, DevolucionProveedor u Otro.</param>
/// <param name="Note">Obligatoria si el motivo es Otro.</param>
public record RemoveStockRequest(List<StockLineInput> Lines, StockReason? Reason, string? Note);

public record CountStockRequest(List<StockLineInput> Lines, string? Note);

public record StockMovementDto(
    int Id,
    StockMovementType Type,
    StockReason? Reason,
    string? Size,
    int Change,
    int QuantityAfter,
    decimal? UnitCost,
    int? SaleId,
    string? Note,
    DateTime CreatedAt
);

public record SetOfferRequest(decimal Price, DateOnly? StartsOn, DateOnly? EndsOn);

public record ProductOfferDto(decimal Price, DateOnly? StartsOn, DateOnly? EndsOn, bool IsActive);

public record PageParams(int Page = 1, int PageSize = 20)
{
    public const int MaxPageSize = 100;
    private const int MaxPage = int.MaxValue / MaxPageSize; // evita desbordar el offset

    public int SafePage => Math.Clamp(Page, 1, MaxPage);
    public int SafePageSize => Math.Clamp(PageSize, 1, MaxPageSize);
    public int Offset => (SafePage - 1) * SafePageSize;
}
