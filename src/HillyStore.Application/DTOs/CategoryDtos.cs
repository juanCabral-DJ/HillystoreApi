using HillyStore.Domain.Enums;

namespace HillyStore.Application.DTOs;

public record CategoryDto(
    int Id,
    string Name,
    string Slug,
    bool UsesSizes,
    int SortOrder,
    bool IsActive,
    string? ImageUrl = null,
    Audience? Audience = null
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
