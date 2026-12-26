using HillyStore.Domain.Common;
using HillyStore.Domain.Enums;

namespace HillyStore.Domain.Entities;

public class Category : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    /// <summary>Público de la categoría; null = mujeres y hombres.</summary>
    public Audience? Audience { get; set; }
    public bool UsesSizes { get; set; } = true;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Product> Products { get; set; } = new List<Product>();
}
