namespace CleanArchitecture.Application.Common.Exceptions;

/// <summary>
/// The action is based on a state that has changed meanwhile (e.g. someone else already changed the order's status).
/// Answered 409 with the French message: the user reloads and decides again.
/// </summary>
public sealed class ConflictException : Exception
{
    public ConflictException(string message)
        : base(message)
    {
    }
}
