namespace CleanArchitecture.Application.Common.Exceptions;

/// <summary>Wrong credentials, expired or invalid session (HTTP 401). The message never reveals whether an account exists.</summary>
public class AuthenticationFailedException : Exception
{
    public AuthenticationFailedException(string message) : base(message)
    {
    }
}

/// <summary>Authenticated but not allowed (HTTP 403), e.g. disabled account or no active shop.</summary>
public class AccessDeniedException : Exception
{
    public AccessDeniedException(string message) : base(message)
    {
    }
}
