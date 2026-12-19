namespace CleanArchitecture.Domain.Exceptions;

/// <summary>
/// Thrown when an operation would break a business rule of the domain
/// (for example an invalid subdomain or a forbidden status transition).
/// </summary>
public class DomainException : Exception
{
    public DomainException(string message) : base(message)
    {
    }
}
