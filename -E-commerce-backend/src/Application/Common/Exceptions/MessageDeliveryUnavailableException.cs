namespace CleanArchitecture.Application.Common.Exceptions;

/// <summary>No email or SMS provider is configured: the message was NOT sent (returned as HTTP 503).</summary>
public class MessageDeliveryUnavailableException : Exception
{
    public MessageDeliveryUnavailableException(string channel)
        : base($"Aucun fournisseur d'envoi ({channel}) n'est configuré : le message n'a pas été envoyé.")
    {
        Channel = channel;
    }

    public string Channel { get; }
}
