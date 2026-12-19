using System.Text.RegularExpressions;

namespace CleanArchitecture.Domain.Common;

/// <summary>
/// One normalised form per email / phone number, so "Amina@Mail.TN" and "amina@mail.tn",
/// or "98 123 456" and "+216 98 123 456", are recognised as the same contact.
/// </summary>
public static partial class ContactNormalizer
{
    public const string TunisiaCallingCode = "+216";

    public static string? NormalizeEmail(string? email) =>
        string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();

    /// <summary>
    /// Returns the number in E.164 format (e.g. "+21698123456"), or null when it is not a valid number.
    /// Tunisian numbers may be typed with 8 digits only ("98 123 456").
    /// </summary>
    public static string? NormalizePhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            return null;
        }

        var compact = new string(phone.Where(c => !char.IsWhiteSpace(c) && c is not ('-' or '.' or '(' or ')')).ToArray());

        if (compact.StartsWith("00", StringComparison.Ordinal))
        {
            compact = "+" + compact[2..];
        }

        if (TunisianLocalNumber().IsMatch(compact))
        {
            return TunisiaCallingCode + compact;
        }

        if (TunisianWithoutPlus().IsMatch(compact))
        {
            return "+" + compact;
        }

        if (compact.StartsWith(TunisiaCallingCode, StringComparison.Ordinal))
        {
            // Tunisian numbers always have exactly 8 digits after +216.
            return TunisianInternational().IsMatch(compact) ? compact : null;
        }

        return E164Number().IsMatch(compact) ? compact : null;
    }

    [GeneratedRegex("^[2-9][0-9]{7}$")]
    private static partial Regex TunisianLocalNumber();

    [GeneratedRegex("^216[2-9][0-9]{7}$")]
    private static partial Regex TunisianWithoutPlus();

    [GeneratedRegex(@"^\+216[2-9][0-9]{7}$")]
    private static partial Regex TunisianInternational();

    [GeneratedRegex(@"^\+[1-9][0-9]{7,14}$")]
    private static partial Regex E164Number();
}
