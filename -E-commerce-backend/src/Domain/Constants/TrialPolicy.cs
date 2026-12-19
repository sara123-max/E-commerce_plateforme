namespace CleanArchitecture.Domain.Constants;

/// <summary>
/// Free trial rules (decision D7 / US-078): 14 days, limited to 100 products and 2 users,
/// whatever plan the merchant chooses afterwards.
/// </summary>
public static class TrialPolicy
{
    public static readonly TimeSpan Duration = TimeSpan.FromDays(14);
    public const int MaxProducts = 100;
    public const int MaxUsers = 2;
}
