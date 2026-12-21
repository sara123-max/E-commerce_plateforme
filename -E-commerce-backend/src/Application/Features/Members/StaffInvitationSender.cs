using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CleanArchitecture.Application.Features.Members;

/// <summary>
/// Writes the French invitation message (link valid 7 days, single use) and sends it by email or SMS through the
/// existing senders. A provider failure is reported as <see cref="MessageDeliveryUnavailableException"/> (HTTP 503):
/// the caller's transaction is then rolled back, so no invitation is ever shown as sent when it was not.
/// Neither the link nor the token is ever logged.
/// </summary>
public sealed class StaffInvitationSender
{
    private readonly IEmailSender _email;
    private readonly ISmsSender _sms;
    private readonly IFrontendUrls _urls;
    private readonly ILogger<StaffInvitationSender> _logger;

    public StaffInvitationSender(IEmailSender email, ISmsSender sms, IFrontendUrls urls, ILogger<StaffInvitationSender> logger)
    {
        _email = email;
        _sms = sms;
        _urls = urls;
        _logger = logger;
    }

    public async Task SendAsync(StaffInvitation invitation, string token, string storeName, CancellationToken cancellationToken)
    {
        var link = _urls.StaffInvitation(token);
        var role = TeamRules.RoleLabel(invitation.Role);
        var days = (int)StaffInvitationPolicy.Lifetime.TotalDays;

        try
        {
            if (invitation.Channel == VerificationChannel.Email)
            {
                var body =
                    $"Bonjour,\n\nVous êtes invité(e) à rejoindre l'équipe de la boutique « {storeName} » sur TUNIshop, " +
                    $"avec le rôle {role}.\n\nOuvrez ce lien pour accepter l'invitation (valable {days} jours, utilisable une seule fois) :\n{link}\n\n" +
                    "Si vous ne connaissez pas cette boutique, ignorez ce message.\n\nL'équipe TUNIshop";

                await _email.SendAsync(invitation.Contact, $"Invitation à rejoindre {storeName} sur TUNIshop", body, cancellationToken);
            }
            else
            {
                await _sms.SendAsync(
                    invitation.Contact,
                    $"TUNIshop : vous êtes invité(e) à rejoindre « {storeName} » ({role}). Lien valable {days} jours : {link}",
                    cancellationToken);
            }
        }
        catch (Exception ex) when (ex is not MessageDeliveryUnavailableException and not OperationCanceledException)
        {
            // Only the kind of failure: the exception text of a provider could contain the recipient or the message.
            _logger.LogWarning("A staff invitation could not be sent by {Channel} ({ErrorType}).", invitation.Channel, ex.GetType().Name);
            throw MessageDeliveryUnavailableException.SendFailed(invitation.Channel == VerificationChannel.Email ? "e-mail" : "SMS");
        }
    }
}
