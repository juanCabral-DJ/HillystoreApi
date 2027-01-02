using HillyStore.Domain.Enums;

namespace HillyStore.Application.DTOs;

/// <param name="ProductCount">Prendas disponibles hoy; solo en la lista pública.</param>
public record CategoryDto(
    int Id,
    string Name,
    string Slug,
    bool UsesSizes,
    int SortOrder,
    bool IsActive,
    string? ImageUrl = null,
    Audience? Audience = null,
    int? ProductCount = null
);

public record UpsertCategoryRequest(
    string Name,
    string? Slug,
    bool UsesSizes,
    int SortOrder,
    bool IsActive,
    string? ImageUrl = null,
    Audience? Audience = null
);
