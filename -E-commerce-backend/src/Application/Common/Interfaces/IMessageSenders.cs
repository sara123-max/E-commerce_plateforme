namespace CleanArchitecture.Application.Common.Interfaces;

/// <summary>
/// Sends an email. Real providers are chosen before production (CLAUDE.md §11). Until then:
/// Development prints the message to the console marked "NOT SENT"; other environments throw
/// <see cref="Exceptions.MessageDeliveryUnavailableException"/> instead of pretending it was delivered.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken);
}

/// <summary>Sends an SMS. Same development / production rules as <see cref="IEmailSender"/>.</summary>
public interface ISmsSender
{
    Task SendAsync(string to, string text, CancellationToken cancellationToken);
}
