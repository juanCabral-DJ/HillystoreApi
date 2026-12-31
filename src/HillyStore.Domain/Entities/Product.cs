using HillyStore.Domain.Common;
using HillyStore.Domain.Enums;

namespace HillyStore.Domain.Entities;

public class Product : BaseEntity
{
    public int CategoryId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    /// <summary>Costo de compra. Solo se muestra en el panel.</summary>
    public decimal? Cost { get; set; }
    public decimal? OfferPrice { get; set; }
    public DateOnly? OfferStartsOn { get; set; }
    /// <summary>Último día de la oferta, incluido.</summary>
    public DateOnly? OfferEndsOn { get; set; }
    /// <summary>Existencias de prendas sin tallas; null = sin contar.</summary>
    public int? Quantity { get; set; }
    public Audience Audience { get; set; } = Audience.Mujeres;
    public bool IsAvailable { get; set; } = true;
    public bool IsFeatured { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Category Category { get; set; } = null!;
    public ICollection<ProductSize> Sizes { get; set; } = new List<ProductSize>();
    public ICollection<ProductImage> Images { get; set; } = new List<ProductImage>();

    /// <summary>Sin contar no cuenta como agotada: manda el interruptor de disponibilidad.</summary>
    public bool IsSoldOut => Sizes.Count > 0 ? Sizes.All(s => s.Quantity == 0) : Quantity == 0;

    public bool HasActiveOffer(DateOnly today) =>
        OfferPrice is not null && !(OfferStartsOn > today) && !(OfferEndsOn < today);

    public decimal CurrentPrice(DateOnly today) => HasActiveOffer(today) ? OfferPrice!.Value : Price;
}
