using CleanArchitecture.Domain.Enums;
namespace CleanArchitecture.Application.Features.Auth.Common;

/// <summary>Shows where a code was sent without revealing the whole contact ("a***@mail.tn", "+216*****456").</summary>
public static class ContactMasking
{
    public static string Mask(VerificationChannel channel, string destination)
    {
        if (channel == VerificationChannel.Email)
        {
            var at = destination.IndexOf('@');
            return at <= 0 ? "***" : $"{destination[0]}***{destination[at..]}";
        }

        return destination.Length <= 7
            ? "***"
            : $"{destination[..4]}{new string('*', destination.Length - 7)}{destination[^3..]}";
    }
}
