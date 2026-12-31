using HillyStore.Domain.Enums;

namespace HillyStore.Application.DTOs;

public record ProductSizeDto(
    int Id,
    string Label,
    bool InStock
);

public record ProductImageDto(
    int Id,
    string Url,
    int SortOrder,
    bool IsPrimary
);

/// <param name="Price">Precio que se cobra hoy, con la oferta aplicada si hay una vigente.</param>
/// <param name="OriginalPrice">Precio normal, para mostrarlo tachado; null si no hay oferta vigente.</param>
public record ProductListItemDto(
    int Id,
    string Name,
    string Slug,
    decimal Price,
    Audience Audience,
    bool IsAvailable,
    bool IsFeatured,
    int CategoryId,
    string CategoryName,
    string CategorySlug,
    bool UsesSizes,
    string? PrimaryImageUrl,
    IReadOnlyList<string> AvailableSizes,
    decimal? OriginalPrice,
    DateOnly? OfferEndsOn
);

public record ProductDetailDto(
    int Id,
    string Name,
    string Slug,
    string? Description,
    decimal Price,
    Audience Audience,
    bool IsAvailable,
    bool IsFeatured,
    int CategoryId,
    string CategoryName,
    string CategorySlug,
    bool UsesSizes,
    IReadOnlyList<ProductSizeDto> Sizes,
    IReadOnlyList<ProductImageDto> Images,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    decimal? OriginalPrice,
    DateOnly? OfferEndsOn
);

public record AdminProductSizeDto(int Id, string Label, bool InStock, int? Quantity);

/// <summary>Detalle para el panel: Price es el precio normal e incluye costo y existencias.</summary>
/// <param name="Quantity">Existencias de una prenda sin tallas; null = sin contar.</param>
public record AdminProductDto(
    int Id,
    string Name,
    string Slug,
    string? Description,
    decimal Price,
    Audience Audience,
    bool IsAvailable,
    bool IsFeatured,
    int CategoryId,
    string CategoryName,
    string CategorySlug,
    bool UsesSizes,
    IReadOnlyList<AdminProductSizeDto> Sizes,
    IReadOnlyList<ProductImageDto> Images,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    decimal? Cost,
    int? Quantity,
    bool IsSoldOut,
    ProductOfferDto? Offer
);

public record UpsertProductSizeInput(
    string Label,
    bool InStock
);

public record CreateProductRequest(
    string Name,
    string? Slug,
    string? Description,
    decimal Price,
    Audience Audience,
    int CategoryId,
    bool IsAvailable,
    bool IsFeatured,
    List<UpsertProductSizeInput>? Sizes,
    decimal? Cost = null
);

/// <param name="Cost">Si se omite, conserva el costo guardado.</param>
public record UpdateProductRequest(
    string Name,
    string? Slug,
    string? Description,
    decimal Price,
    Audience Audience,
    int CategoryId,
    bool IsAvailable,
    bool IsFeatured,
    List<UpsertProductSizeInput>? Sizes,
    decimal? Cost = null
);

public record UpdateProductAvailabilityRequest(bool IsAvailable);

public enum StockFilter
{
    SinContar,
    Bajo,
    Agotado
}

/// <param name="Stock">Solo se usa en el panel.</param>
public record ProductFilterParams(
    Audience? Audience = null,
    string? Category = null,
    int? CategoryId = null,
    string? Size = null,
    string? Search = null,
    bool? IsAvailable = null,
    bool? IsFeatured = null,
    bool? OnOffer = null,
    StockFilter? Stock = null,
    int Page = 1,
    int PageSize = 12
)
{
    public const int MaxPageSize = 48;
    public const int MaxPage = int.MaxValue / MaxPageSize; // evita desbordar el offset
}
