using CleanArchitecture.Application.Common.Interfaces;

namespace CleanArchitecture.Web.Services;

/// <summary>
/// The connection's IP address. Behind a reverse proxy, configure ForwardedHeaders (Phase 9 deployment)
/// so this is the visitor's address and not the proxy's. Never read from a client-supplied header here.
/// </summary>
public sealed class ClientInfo : IClientInfo
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public ClientInfo(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public string? IpAddress => _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
}
