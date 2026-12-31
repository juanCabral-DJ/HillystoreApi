namespace HillyStore.Domain.Enums;

/// <summary>Motivo de una entrada o salida manual.</summary>
public enum StockReason
{
    // Entradas
    Compra,
    DevolucionCliente,
    Encontrada,

    // Salidas
    Danada,
    Perdida,
    UsoPropio,
    Regalo,
    DevolucionProveedor,

    // Ambas; exige una nota
    Otro
}
