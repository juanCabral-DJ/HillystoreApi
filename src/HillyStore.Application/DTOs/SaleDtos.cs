using HillyStore.Application.Common.Models;
using HillyStore.Domain.Enums;

namespace HillyStore.Application.DTOs;

/// <param name="ProductId">Obligatorio en 'Inventario'. El precio lo pone el sistema, con la oferta vigente.</param>
/// <param name="Description">Obligatoria en 'Shein', igual que UnitPrice.</param>
/// <param name="DiscountPercentage">Descuento de la línea. Usa este o DiscountAmount, no ambos.</param>
/// <param name="Link">Enlace del encargo; solo en 'Shein'.</param>
public record SaleItemInput(
    SaleItemKind Kind,
    int? ProductId,
    string? Size,
    string? Description,
    decimal? UnitPrice,
    decimal? UnitCost,
    int Quantity,
    decimal? DiscountPercentage,
    decimal? DiscountAmount,
    string? Link = null
);

public record AddPaymentRequest(decimal Amount, PaymentMethod Method, DateTimeOffset? PaidAt, Guid? RequestId);

/// <param name="Customer">Cliente nuevo; si el teléfono ya existe se usa el registrado.</param>
/// <param name="RedeemReward">Canjea la tarjeta de fidelidad. No se combina con otro descuento sobre el total.</param>
/// <param name="RequestId">Opcional: repetir la petición con el mismo valor no crea otra venta.</param>
/// <param name="WebOrderId">Pedido de la página que se convierte en esta venta; queda confirmado.</param>
public record CreateSaleRequest(
    int? CustomerId,
    UpsertCustomerRequest? Customer,
    List<SaleItemInput> Items,
    decimal? DiscountPercentage,
    decimal? DiscountAmount,
    bool RedeemReward,
    AddPaymentRequest? Payment,
    DateTimeOffset? SoldAt,
    string? Notes,
    Guid? RequestId,
    int? WebOrderId = null
);

/// <param name="RefundPayments">Obligatorio si hay abonos: true si se devolvió el dinero, false si la tienda lo conserva.</param>
/// <param name="RefundMethod">Obligatorio si se devolvió el dinero.</param>
/// <param name="SheinItems">Obligatorio para los encargos ya comprados: qué pasa con cada uno.</param>
public record CancelSaleRequest(string Reason, bool? RefundPayments, PaymentMethod? RefundMethod, List<SheinCancellationInput>? SheinItems = null);

/// <param name="IsDamaged">True si no puede volver a venderse: queda registrada como pérdida.</param>
/// <param name="Shein">Obligatorio en un encargo ya comprado, salvo que vuelva dañado.</param>
public record SaleReturnItemInput(int SaleItemId, int Quantity, bool IsDamaged, SheinReleaseInput? Shein = null);

/// <param name="RefundMethod">Obligatorio si hay que devolver dinero: primero se reduce lo que el cliente debe.</param>
public record CreateSaleReturnRequest(List<SaleReturnItemInput> Items, string Reason, PaymentMethod? RefundMethod, Guid? RequestId);

public record SaleReturnItemDto(int SaleItemId, int Quantity, decimal Amount, bool IsDamaged);

public record SaleReturnDto(int Id, decimal Amount, string Reason, DateTime CreatedAt, IReadOnlyList<SaleReturnItemDto> Items);

public record SaleRefundDto(int Id, decimal Amount, PaymentMethod Method, DateTime RefundedAt);

public record VoidPaymentRequest(string Reason);

public record SaleItemDto(
    int Id,
    SaleItemKind Kind,
    int? ProductId,
    string Description,
    string? Size,
    int Quantity,
    decimal RegularPrice,
    decimal UnitPrice,
    decimal? UnitCost,
    decimal DiscountAmount,
    decimal Total,
    int ReturnedQuantity,
    SheinStatus? SheinStatus,
    string? Link
);

public record SalePaymentDto(
    int Id,
    decimal Amount,
    PaymentMethod Method,
    DateTime PaidAt,
    DateTime? VoidedAt,
    string? VoidReason
);

/// <param name="Total">Subtotal − DiscountAmount − ReturnedAmount.</param>
/// <param name="PaidAmount">Abonos menos reembolsos.</param>
public record SaleDto(
    int Id,
    SaleStatus Status,
    int? CustomerId,
    string? CustomerName,
    string? CustomerPhone,
    DateTime SoldAt,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal ReturnedAmount,
    decimal Total,
    decimal PaidAmount,
    decimal Balance,
    decimal RefundedAmount,
    int StampsEarned,
    int StampsSpent,
    string? Notes,
    DateTime? CancelledAt,
    string? CancelReason,
    IReadOnlyList<SaleItemDto> Items,
    IReadOnlyList<SalePaymentDto> Payments,
    IReadOnlyList<SaleReturnDto> Returns,
    IReadOnlyList<SaleRefundDto> Refunds
);

public record SaleListItemDto(
    int Id,
    SaleStatus Status,
    int? CustomerId,
    string? CustomerName,
    DateTime SoldAt,
    int ItemCount,
    decimal Total,
    decimal PaidAmount,
    decimal Balance,
    string? CustomerPhone
);

/// <param name="From">Primer día, en hora de la tienda.</param>
/// <param name="To">Último día, incluido.</param>
/// <param name="Search">Nombre o teléfono del cliente, o número de venta.</param>
/// <param name="MissingCost">True: solo ventas con alguna prenda sin costo.</param>
public record SaleFilterParams(
    DateOnly? From = null,
    DateOnly? To = null,
    SaleStatus? Status = null,
    int? CustomerId = null,
    string? Search = null,
    bool? MissingCost = null,
    int Page = 1,
    int PageSize = 20
);

public record ReceivableDto(
    int CustomerId,
    string CustomerName,
    string? CustomerPhone,
    int SaleCount,
    decimal Balance,
    DateTime OldestSaleAt
);

public record ReceivablesDto(decimal TotalBalance, PaginatedResponse<ReceivableDto> Customers);
