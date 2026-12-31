namespace HillyStore.Domain.Enums;

public enum SaleItemKind
{
    /// <summary>Prenda del catálogo: descuenta existencias.</summary>
    Inventario,
    /// <summary>Encargo de Shein: no toca el inventario.</summary>
    Shein
}
