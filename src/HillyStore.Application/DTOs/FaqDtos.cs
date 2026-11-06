namespace HillyStore.Application.DTOs;

public record FaqDto(
    int Id,
    string Question,
    string Answer,
    int SortOrder,
    bool IsActive
);

public record UpsertFaqRequest(
    string Question,
    string Answer,
    int SortOrder,
    bool IsActive
);
