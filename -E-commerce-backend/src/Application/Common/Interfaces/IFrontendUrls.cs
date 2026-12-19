namespace CleanArchitecture.Application.Common.Interfaces;

/// <summary>Links to pages of the React app, sent in emails (base URL from configuration "App:FrontendBaseUrl").</summary>
public interface IFrontendUrls
{
    string PasswordReset(string userId, string token);
}
