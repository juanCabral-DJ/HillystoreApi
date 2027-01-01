namespace HillyStore.Domain.Enums;

public enum WebOrderStatus
{
    Pendiente,
    Confirmado,
    Rechazado,
    /// <summary>No se guarda: es un pedido pendiente que superó WebOrder.Lifetime.</summary>
    Caducado
}
