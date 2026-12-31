using HillyStore.Domain.Common;

namespace HillyStore.Domain.Entities;

public class StoreSettings : BaseEntity
{
    public string WhatsAppNumber { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string OpensAt { get; set; } = "09:00";
    public string ClosesAt { get; set; } = "17:00";
    public string InstagramUrl { get; set; } = string.Empty;
    public string? FacebookUrl { get; set; }
    public string? TikTokUrl { get; set; }
    public int DepositPercentage { get; set; } = 50;
    public int SheinMinDays { get; set; } = 15;
    public int SheinMaxDays { get; set; } = 20;
    public bool LoyaltyEnabled { get; set; }
    public int LoyaltyStampsRequired { get; set; } = 10;
    public decimal LoyaltyMinPurchase { get; set; }
    public int LoyaltyRewardPercentage { get; set; } = 20;
}
