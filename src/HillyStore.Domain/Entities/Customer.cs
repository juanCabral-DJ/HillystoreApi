using HillyStore.Domain.Common;

namespace HillyStore.Domain.Entities;

public class Customer : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    /// <summary>Solo dígitos, sin el 1 de país en números dominicanos.</summary>
    public string? Phone { get; set; }
    /// <summary>Sellos disponibles en la tarjeta de fidelidad.</summary>
    public int Stamps { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Sale> Sales { get; set; } = new List<Sale>();
}
