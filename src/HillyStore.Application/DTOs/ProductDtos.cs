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
    IReadOnlyList<string> AvailableSizes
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
    DateTime UpdatedAt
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
    List<UpsertProductSizeInput>? Sizes
);

public record UpdateProductRequest(
    string Name,
    string? Slug,
    string? Description,
    decimal Price,
    Audience Audience,
    int CategoryId,
    bool IsAvailable,
    bool IsFeatured,
    List<UpsertProductSizeInput>? Sizes
);

public record UpdateProductAvailabilityRequest(bool IsAvailable);

public record ProductFilterParams(
    Audience? Audience = null,
    string? Category = null,
    int? CategoryId = null,
    string? Size = null,
    string? Search = null,
    bool? IsAvailable = null,
    bool? IsFeatured = null,
    int Page = 1,
    int PageSize = 12
)
{
    public const int MaxPageSize = 48;
    public const int MaxPage = int.MaxValue / MaxPageSize; // evita desbordar el offset
}
