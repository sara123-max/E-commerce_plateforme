namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// One Warning / Error / Critical log line of the API, kept for the Super Admin (US-063, D48). Platform-level (not
/// tenant-owned): <see cref="StoreId"/> is the shop of the request that produced it, when there was one. The message is
/// cleaned of secrets and personal contacts before it is stored, and lines older than the retention are deleted.
/// </summary>
public class SystemLog : BaseEntity
{
    public const int LevelMaxLength = 16;
    public const int CategoryMaxLength = 200;
    public const int MessageMaxLength = 4000;
    public const int ExceptionMaxLength = 4000;
    public const int RequestPathMaxLength = 300;

    // Required by EF Core.
    private SystemLog()
    {
    }

    /// <param name="severity">2 Information, 3 Warning, 4 Error, 5 Critical (Microsoft.Extensions.Logging.LogLevel).</param>
    public SystemLog(
        DateTimeOffset timestamp, string level, int severity, string category, string message, string? exception, int? storeId,
        string? requestPath)
    {
        Timestamp = timestamp;
        Level = Truncate(level, LevelMaxLength);
        Severity = severity;
        Category = Truncate(category, CategoryMaxLength);
        Message = Truncate(message, MessageMaxLength);
        Exception = exception is null ? null : Truncate(exception, ExceptionMaxLength);
        StoreId = storeId;
        RequestPath = requestPath is null ? null : Truncate(requestPath, RequestPathMaxLength);
    }

    public DateTimeOffset Timestamp { get; private set; }

    /// <summary>"Warning", "Error" or "Critical".</summary>
    public string Level { get; private set; } = string.Empty;

    /// <summary>Numeric level, to filter "this level and above".</summary>
    public int Severity { get; private set; }

    /// <summary>Where it was logged (class name), e.g. "CleanArchitecture.Application.Features.Notifications.NotificationDispatcher".</summary>
    public string Category { get; private set; } = string.Empty;

    public string Message { get; private set; } = string.Empty;

    /// <summary>Exception type and message (cleaned), and the first lines of its stack trace.</summary>
    public string? Exception { get; private set; }

    public int? StoreId { get; private set; }

    /// <summary>HTTP method and path of the request (never the query string or the body).</summary>
    public string? RequestPath { get; private set; }

    private static string Truncate(string value, int max) => value.Length > max ? value[..max] : value;
}
