namespace CleanArchitecture.Application.Common.Exceptions;

/// <summary>
/// A resource does not exist IN THE CURRENT SHOP (404 with a French message). A row of another shop is
/// invisible because of the tenant filter, so it gets exactly the same answer as a row that does not exist.
/// </summary>
public class ResourceNotFoundException : Exception
{
    public ResourceNotFoundException(string message) : base(message)
    {
    }
}
