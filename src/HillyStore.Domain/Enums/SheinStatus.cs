namespace HillyStore.Domain.Enums;

/// <summary>Paso en que va un encargo, en orden. Cancelado: se anuló o se devolvió por completo.</summary>
public enum SheinStatus
{
    PorComprar,
    Comprado,
    EnCamino,
    Llego,
    Entregado,
    Cancelado
}
