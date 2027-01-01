using HillyStore.Domain.Common;
using HillyStore.Domain.Enums;

namespace HillyStore.Domain.Entities;

/// <summary>Pedido hecho en la página. No reserva existencias: se descuentan al convertirlo en venta.</summary>
public class WebOrder : BaseEntity
{
    /// <summary>Tiempo que un pedido espera confirmación antes de caducar.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    public Guid? RequestId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public WebOrderStatus Status { get; set; } = WebOrderStatus.Pendiente;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAt { get; set; }
    public string? RejectReason { get; set; }
    public int? SaleId { get; set; }

    public Sale? Sale { get; set; }
    public ICollection<WebOrderItem> Items { get; set; } = new List<WebOrderItem>();

    public WebOrderStatus CurrentStatus(DateTime now) =>
        Status == WebOrderStatus.Pendiente && CreatedAt < now - Lifetime ? WebOrderStatus.Caducado : Status;
}
