namespace HillyStore.Application.DTOs;

public record CategoryDto(
    int Id,
    string Name,
    string Slug,
    bool UsesSizes,
    int SortOrder,
    bool IsActive
);

public record UpsertCategoryRequest(
    string Name,
    string? Slug,
    bool UsesSizes,
    int SortOrder,
    bool IsActive
);
