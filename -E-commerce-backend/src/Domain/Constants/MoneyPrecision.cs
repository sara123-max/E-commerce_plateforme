namespace CleanArchitecture.Domain.Constants;

/// <summary>
/// Storage precision for every monetary amount (decision D14).
/// The Tunisian dinar has 1000 millimes, so amounts keep 3 decimal places (119.500 DT).
/// </summary>
public static class MoneyPrecision
{
    public const int Precision = 18;
    public const int Scale = 3;
}
