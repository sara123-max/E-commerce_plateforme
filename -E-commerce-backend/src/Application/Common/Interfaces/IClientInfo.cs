namespace CleanArchitecture.Application.Common.Interfaces;

/// <summary>Information about the caller of the current request (for the audit log).</summary>
public interface IClientInfo
{
    /// <summary>The caller's IP address as seen by the server, or null outside an HTTP request.</summary>
    string? IpAddress { get; }
}
