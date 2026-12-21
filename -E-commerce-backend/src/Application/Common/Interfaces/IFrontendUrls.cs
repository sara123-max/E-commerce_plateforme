namespace CleanArchitecture.Application.Common.Interfaces;

/// <summary>Links to pages of the React app, sent in emails (base URL from configuration "App:FrontendBaseUrl").</summary>
public interface IFrontendUrls
{
    string PasswordReset(string userId, string token);

    /// <summary>
    /// Staff invitation page (D52). The token is put in the URL FRAGMENT (after '#'): browsers never send it to a
    /// server, so it does not end up in server logs or Referer headers.
    /// </summary>
    string StaffInvitation(string token);
}
