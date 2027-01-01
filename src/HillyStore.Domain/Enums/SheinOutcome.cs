namespace HillyStore.Domain.Enums;

/// <summary>Qué pasa con un encargo ya comprado que el cliente no se queda.</summary>
public enum SheinOutcome
{
    /// <summary>Pasa a una prenda del catálogo para venderla.</summary>
    Inventario,
    Perdida,
    /// <summary>Shein devolvió el dinero.</summary>
    Reembolsado
}
