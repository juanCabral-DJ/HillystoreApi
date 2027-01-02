using HillyStore.Application.Common.Models;
using HillyStore.Domain.Enums;

namespace HillyStore.Application.DTOs;

/// <param name="UnitCost">Costo por unidad, sin el envío ni los impuestos del pedido.</param>
public record SheinPurchaseItemInput(int SaleItemId, decimal? UnitCost);

/// <summary>Una compra a Shein con los encargos de uno o varios clientes.</summary>
/// <param name="ExtraCost">Envío, impuestos y aduana del pedido: se reparte entre las prendas según su costo.</param>
public record PurchaseSheinOrdersRequest(
    List<SheinPurchaseItemInput> Items,
    string? SupplierOrderNumber,
    string? TrackingNumber,
    decimal? ExtraCost,
    DateOnly? PurchasedOn
);

/// <param name="Status">También permite volver a un paso anterior para corregir un error.</param>
/// <param name="On">Día en que llegó o se entregó; hoy si se omite.</param>
public record ChangeSheinStatusRequest(List<int> SaleItemIds, SheinStatus Status, DateOnly? On, string? TrackingNumber);

/// <summary>Destino de un encargo ya comprado que el cliente no se queda.</summary>
/// <param name="ProductId">Obligatorio si pasa al inventario.</param>
public record SheinReleaseInput(SheinOutcome Outcome, int? ProductId = null, string? Size = null);

public record SheinCancellationInput(int SaleItemId, SheinOutcome Outcome, int? ProductId = null, string? Size = null);

/// <param name="Quantity">Unidades que el cliente conserva.</param>
/// <param name="HasDeposit">True si lo pagado cubre el anticipo de los ajustes.</param>
/// <param name="ItemTotal">Precio de las unidades que conserva, con el descuento del encargo y sin el de la venta completa.</param>
/// <param name="DaysWaiting">Días desde que llegó sin que lo recojan.</param>
public record SheinOrderDto(
    int SaleItemId,
    int SaleId,
    DateTime SoldAt,
    string? CustomerName,
    string? CustomerPhone,
    string Description,
    string? Size,
    int Quantity,
    decimal? UnitCost,
    SheinStatus Status,
    string? Link,
    int? PurchaseId,
    string? SupplierOrderNumber,
    string? TrackingNumber,
    DateOnly? PurchasedOn,
    DateOnly? ExpectedOn,
    DateOnly? ArrivedOn,
    DateOnly? DeliveredOn,
    bool IsLate,
    int? DaysWaiting,
    decimal SaleTotal,
    decimal SaleBalance,
    bool HasDeposit,
    decimal ItemTotal
);

/// <param name="Status">Sin estado: todos los que faltan por entregar.</param>
/// <param name="Search">Cliente, teléfono, descripción, pedido de Shein, rastreo o número de venta.</param>
public record SheinFilterParams(SheinStatus? Status = null, bool? Late = null, string? Search = null, int Page = 1, int PageSize = 20);

/// <param name="ToBuyWithoutDeposit">Por comprar cuyo cliente no ha cubierto el anticipo.</param>
public record SheinSummaryDto(int ToBuy, int Purchased, int InTransit, int Arrived, int Late, int ToBuyWithoutDeposit, int Delivered);

/// <summary>Avanza a la vez los encargos de una compra que van por detrás de ese paso.</summary>
/// <param name="Status">EnCamino o Llego. La entrega se marca por cliente.</param>
public record MoveSheinPurchaseRequest(SheinStatus Status, DateOnly? On, string? TrackingNumber);

/// <param name="TotalCost">Costo de los encargos con el envío incluido, menos lo que Shein reembolsó.</param>
/// <param name="Pending">Encargos que aún no han llegado.</param>
public record SheinPurchaseDto(
    int Id,
    string? SupplierOrderNumber,
    DateOnly PurchasedOn,
    DateOnly? ExpectedOn,
    decimal ExtraCost,
    decimal TotalCost,
    int CustomerCount,
    int Pending,
    bool IsLate,
    IReadOnlyList<SheinOrderDto> Orders
);

/// <param name="Open">True: solo compras con encargos por llegar.</param>
public record SheinPurchaseFilterParams(bool? Open = null, int Page = 1, int PageSize = 20);
