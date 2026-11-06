namespace HillyStore.Application.DTOs;

public record StoreSettingsDto(
    string WhatsAppNumber,
    string Address,
    string OpensAt,
    string ClosesAt,
    string InstagramUrl,
    string? FacebookUrl,
    string? TikTokUrl,
    int DepositPercentage,
    int SheinMinDays,
    int SheinMaxDays
);

public record UpdateStoreSettingsRequest(
    string WhatsAppNumber,
    string Address,
    string OpensAt,
    string ClosesAt,
    string InstagramUrl,
    string? FacebookUrl,
    string? TikTokUrl,
    int DepositPercentage,
    int SheinMinDays,
    int SheinMaxDays
);
