using HillyStore.Domain.Enums;

namespace HillyStore.Application.DTOs;

/// <param name="ProductId">Obligatorio en 'Inventario'.</param>
/// <param name="Link">Obligatorio en 'Shein'.</param>
public record WebOrderItemInput(SaleItemKind Kind, int? ProductId, string? Link, string? Size, int Quantity, string? Notes);

/// <param name="RequestId">Repetir la petición con el mismo valor no crea otro pedido.</param>
public record CreateWebOrderRequest(string Name, string Phone, List<WebOrderItemInput> Items, string? Notes, Guid? RequestId);

/// <param name="Total">Suma de las prendas del catálogo; no incluye los encargos de Shein.</param>
/// <param name="HasItemsToQuote">True si hay encargos de Shein por cotizar.</param>
public record WebOrderReceiptDto(int Number, decimal Total, bool HasItemsToQuote);

/// <param name="QuotedPrice">Precio que vio el cliente.</param>
/// <param name="CurrentPrice">Precio de hoy, el que se cobrará; null en Shein o si la prenda se borró.</param>
/// <param name="Available">Existencias actuales; null si no se cuentan o es de Shein.</param>
public record WebOrderItemDto(
    int Id,
    SaleItemKind Kind,
    int? ProductId,
    string Description,
    string? Size,
    int Quantity,
    decimal? QuotedPrice,
    decimal? CurrentPrice,
    int? Available,
    string? Link,
    string? Notes
);

/// <param name="CustomerId">Cliente registrado con ese teléfono, si existe.</param>
public record WebOrderDto(
    int Id,
    WebOrderStatus Status,
    string CustomerName,
    string CustomerPhone,
    int? CustomerId,
    string? Notes,
    DateTime CreatedAt,
    DateTime ExpiresAt,
    DateTime? ResolvedAt,
    string? RejectReason,
    int? SaleId,
    IReadOnlyList<WebOrderItemDto> Items
);

public record WebOrderFilterParams(WebOrderStatus? Status = null, string? Search = null, int Page = 1, int PageSize = 20);

public record RejectWebOrderRequest(string Reason);
