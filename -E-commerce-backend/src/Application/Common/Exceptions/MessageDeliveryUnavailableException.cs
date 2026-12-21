namespace CleanArchitecture.Application.Common.Exceptions;

/// <summary>No email or SMS provider is configured: the message was NOT sent (returned as HTTP 503).</summary>
public class MessageDeliveryUnavailableException : Exception
{
    public MessageDeliveryUnavailableException(string channel)
        : base($"Aucun fournisseur d'envoi ({channel}) n'est configuré : le message n'a pas été envoyé.")
    {
        Channel = channel;
    }

    private MessageDeliveryUnavailableException(string channel, string message)
        : base(message)
    {
        Channel = channel;
    }

    /// <summary>
    /// The provider failed while sending: the message was NOT delivered. The provider's exception is not attached on
    /// purpose: its text could contain the recipient or the message (which may hold a link token).
    /// </summary>
    public static MessageDeliveryUnavailableException SendFailed(string channel) =>
        new(channel, $"L'envoi par {channel} a échoué : le message n'a pas été envoyé.");

    public string Channel { get; }
}
