using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Application.Common.Interfaces;

namespace CleanArchitecture.Application.Features.Auth.Common;

public enum VerificationPurpose
{
    Registration = 1,
    PasswordReset = 2
}

/// <summary>Writes the French message for a verification code and sends it by email or SMS.</summary>
public sealed class VerificationCodeSender
{
    private readonly IEmailSender _email;
    private readonly ISmsSender _sms;

    public VerificationCodeSender(IEmailSender email, ISmsSender sms)
    {
        _email = email;
        _sms = sms;
    }

    public Task SendAsync(VerificationChannel channel, string destination, string code, VerificationPurpose purpose, CancellationToken cancellationToken)
    {
        var minutes = (int)RegistrationPolicy.CodeLifetime.TotalMinutes;
        var action = purpose == VerificationPurpose.Registration ? "vérifier votre compte" : "réinitialiser votre mot de passe";

        if (channel == VerificationChannel.Email)
        {
            var body =
                $"Bonjour,\n\nVotre code pour {action} TuniShop est : {code}\n" +
                $"Il est valable {minutes} minutes et ne peut être utilisé qu'une seule fois.\n\n" +
                "Si vous n'êtes pas à l'origine de cette demande, ignorez ce message.\n\nL'équipe TuniShop";

            return _email.SendAsync(destination, "Votre code TuniShop", body, cancellationToken);
        }

        return _sms.SendAsync(destination, $"TuniShop : votre code pour {action} est {code} (valable {minutes} min).", cancellationToken);
    }

    /// <summary>Password recovery of an email account (D17): a single-use link valid 1 hour.</summary>
    public Task SendPasswordResetLinkAsync(string email, string link, CancellationToken cancellationToken)
    {
        var body =
            "Bonjour,\n\nVous avez demandé à réinitialiser votre mot de passe TuniShop.\n" +
            $"Ouvrez ce lien pour choisir un nouveau mot de passe (valable 1 heure, utilisable une seule fois) :\n{link}\n\n" +
            "Si vous n'êtes pas à l'origine de cette demande, ignorez ce message : votre mot de passe reste inchangé.\n\nL'équipe TuniShop";

        return _email.SendAsync(email, "Réinitialisation de votre mot de passe TuniShop", body, cancellationToken);
    }
}
