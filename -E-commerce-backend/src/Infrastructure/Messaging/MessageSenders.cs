using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;

namespace CleanArchitecture.Infrastructure.Messaging;

/// <summary>
/// DEVELOPMENT ONLY (registered only when the environment is Development): writes the email to the
/// console, clearly marked as NOT SENT, so a developer can read the code. Never registered in production.
/// </summary>
public sealed class DevelopmentEmailSender : IEmailSender
{
    private readonly ILogger<DevelopmentEmailSender> _logger;

    public DevelopmentEmailSender(ILogger<DevelopmentEmailSender> logger)
    {
        _logger = logger;
    }

    public Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken)
    {
        _logger.LogWarning(
            "[DEV] E-MAIL NOT SENT (no provider configured) | To: {To} | Subject: {Subject}{NewLine}{Body}",
            to, subject, Environment.NewLine, body);
        return Task.CompletedTask;
    }
}

/// <summary>DEVELOPMENT ONLY: writes the SMS to the console, marked as NOT SENT.</summary>
public sealed class DevelopmentSmsSender : ISmsSender
{
    private readonly ILogger<DevelopmentSmsSender> _logger;

    public DevelopmentSmsSender(ILogger<DevelopmentSmsSender> logger)
    {
        _logger = logger;
    }

    public Task SendAsync(string to, string text, CancellationToken cancellationToken)
    {
        _logger.LogWarning("[DEV] SMS NOT SENT (no provider configured) | To: {To} | {Text}", to, text);
        return Task.CompletedTask;
    }
}

/// <summary>Any non-development environment without a provider: refuses instead of pretending (HTTP 503).</summary>
public sealed class UnavailableEmailSender : IEmailSender
{
    public Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken) =>
        throw new MessageDeliveryUnavailableException("e-mail");
}

public sealed class UnavailableSmsSender : ISmsSender
{
    public Task SendAsync(string to, string text, CancellationToken cancellationToken) =>
        throw new MessageDeliveryUnavailableException("SMS");
}
