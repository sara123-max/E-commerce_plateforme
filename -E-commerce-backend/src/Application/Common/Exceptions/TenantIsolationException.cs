namespace CleanArchitecture.Application.Common.Exceptions;

/// <summary>
/// Thrown when an operation would cross shop boundaries (writing another shop's data, changing a StoreId,
/// switching shop during a request). It always indicates a bug or an attack, never a user error.
/// </summary>
public class TenantIsolationException : Exception
{
    public TenantIsolationException(string message) : base(message)
    {
    }
}
