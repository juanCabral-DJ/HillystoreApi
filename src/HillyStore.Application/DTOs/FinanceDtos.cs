using HillyStore.Domain.Enums;

namespace HillyStore.Application.DTOs;

/// <summary>Sin fechas: del día 1 del mes hasta hoy, en hora de la tienda.</summary>
public record FinancePeriodParams(DateOnly? From = null, DateOnly? To = null);

/// <param name="Offers">Rebajado por precios de oferta.</param>
/// <param name="Items">Descuentos por prenda.</param>
/// <param name="Orders">Descuentos sobre el total.</param>
/// <param name="Loyalty">Recompensas de fidelidad.</param>
public record DiscountTotalsDto(decimal Offers, decimal Items, decimal Orders, decimal Loyalty, decimal Total);

/// <summary>Ventas y mercancía sin costo registrado: mientras existan, la ganancia sale más alta de lo real.</summary>
public record MissingCostDto(int Sales, int Units, decimal Revenue, int LostUnits);

/// <param name="Sold">Total de las ventas no anuladas del período, con sus devoluciones ya restadas.</param>
/// <param name="Collected">Abonos recibidos menos reembolsos, por fecha de cobro.</param>
/// <param name="RetainedDeposits">Abonos conservados de ventas anuladas.</param>
/// <param name="StockLosses">Costo de lo dañado, perdido, regalado o usado, menos lo encontrado, más los encargos de Shein perdidos al anular.</param>
/// <param name="StockPurchases">Compras de mercancía con costo, menos lo devuelto al proveedor. Informativo: no resta ganancia hasta venderse.</param>
/// <param name="SheinPurchases">Encargos comprados a Shein en el período, menos lo que Shein reembolsó.</param>
/// <param name="GrossProfit">Sold − CostOfSales.</param>
/// <param name="NetProfit">GrossProfit + RetainedDeposits − Expenses − StockLosses.</param>
/// <param name="CashFlow">Collected − Expenses − StockPurchases − SheinPurchases.</param>
/// <param name="ProfitIsComplete">False si falta algún costo; ver MissingCost.</param>
public record FinanceFiguresDto(
    int SaleCount,
    decimal Sold,
    decimal Collected,
    decimal CollectedCash,
    decimal CollectedTransfer,
    decimal Refunded,
    decimal CostOfSales,
    decimal GrossProfit,
    decimal RetainedDeposits,
    decimal Expenses,
    decimal StockLosses,
    decimal NetProfit,
    decimal StockPurchases,
    decimal SheinPurchases,
    decimal CashFlow,
    DiscountTotalsDto Discounts,
    MissingCostDto MissingCost,
    bool ProfitIsComplete
);

public record ExpenseByCategoryDto(ExpenseCategory Category, decimal Amount);

public record FinancePointDto(DateOnly StartsOn, decimal Sold, decimal Collected, decimal Expenses);

public enum FinanceInterval
{
    Dia,
    Semana,
    Mes
}

public record ReceivableAgingDto(decimal UpTo15Days, decimal UpTo30Days, decimal UpTo60Days, decimal Over60Days, decimal Total);

/// <param name="Value">Existencias por su costo; no incluye lo que no tiene costo o no se ha contado.</param>
public record InventoryValueDto(int Units, decimal Value, int UncountedProducts, int ProductsWithoutCost);

/// <summary>Resumen del período. Receivables e Inventory son siempre los de hoy.</summary>
public record FinanceSummaryDto(
    DateOnly From,
    DateOnly To,
    DateOnly PreviousFrom,
    DateOnly PreviousTo,
    FinanceFiguresDto Current,
    FinanceFiguresDto Previous,
    IReadOnlyList<ExpenseByCategoryDto> ExpensesByCategory,
    FinanceInterval Interval,
    IReadOnlyList<FinancePointDto> Series,
    ReceivableAgingDto Receivables,
    InventoryValueDto Inventory
);

/// <param name="Profit">Null si alguna unidad vendida no tiene costo.</param>
public record TopProductDto(int? ProductId, string Name, int Units, decimal Revenue, decimal? Profit);

/// <param name="LastSoldAt">Null si nunca se ha vendido.</param>
public record IdleProductDto(int ProductId, string Name, int Quantity, decimal? StockValue, DateTime? LastSoldAt);

/// <param name="ApplyToProduct">Pone el mismo costo en las demás ventas de esa prenda que no lo tienen.</param>
public record SetSaleItemCostRequest(decimal? UnitCost, bool ApplyToProduct = false);
