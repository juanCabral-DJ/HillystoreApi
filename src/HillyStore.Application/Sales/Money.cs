namespace HillyStore.Application.Sales;

public static class Money
{
    public const decimal MaxUnitPrice = 99_999_999.99m;  // columnas numeric(10,2)
    public const decimal MaxTotal = 9_999_999_999.99m;   // columnas numeric(12,2)

    public static decimal Percentage(decimal amount, decimal percentage) =>
        Round(amount * percentage / 100);

    public static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);
}
