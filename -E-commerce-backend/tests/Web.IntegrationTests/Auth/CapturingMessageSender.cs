using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using CleanArchitecture.Application.Common.Interfaces;

namespace CleanArchitecture.Web.IntegrationTests.Auth;

/// <summary>Replaces the email and SMS senders in API tests: keeps every message so tests can read the code.</summary>
public sealed partial class CapturingMessageSender : IEmailSender, ISmsSender
{
    public sealed record SentMessage(string Channel, string To, string Text);

    private readonly ConcurrentQueue<SentMessage> _messages = new();
    private int _failuresLeft;

    public IReadOnlyCollection<SentMessage> Messages => _messages.ToArray();

    /// <summary>The next <paramref name="count"/> sends throw, like a provider that is down.</summary>
    public void FailNext(int count) => Interlocked.Exchange(ref _failuresLeft, count);

    public Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken)
    {
        ThrowIfFailing();
        _messages.Enqueue(new SentMessage("email", to, subject + "\n" + body));
        return Task.CompletedTask;
    }

    public Task SendAsync(string to, string text, CancellationToken cancellationToken)
    {
        ThrowIfFailing();
        _messages.Enqueue(new SentMessage("sms", to, text));
        return Task.CompletedTask;
    }

    private void ThrowIfFailing()
    {
        if (Interlocked.Decrement(ref _failuresLeft) >= 0)
        {
            throw new InvalidOperationException("Fournisseur de messages indisponible (test).");
        }

        Interlocked.Exchange(ref _failuresLeft, 0);
    }

    /// <summary>The 6-digit code of the last message sent to <paramref name="to"/>.</summary>
    public string LastCodeFor(string to)
    {
        var message = _messages.LastOrDefault(m => m.To == to)
            ?? throw new InvalidOperationException($"No message was sent to {to}.");
        return SixDigits().Match(message.Text).Value;
    }

    public void Clear()
    {
        _messages.Clear();
        Interlocked.Exchange(ref _failuresLeft, 0);
    }

    [GeneratedRegex(@"\b[0-9]{6}\b")]
    private static partial Regex SixDigits();
}
