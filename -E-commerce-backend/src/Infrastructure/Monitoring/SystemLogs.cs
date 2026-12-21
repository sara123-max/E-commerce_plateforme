using System.Text.RegularExpressions;
using System.Threading.Channels;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Infrastructure.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CleanArchitecture.Infrastructure.Monitoring;

public sealed class SystemLogOptions
{
    public const string SectionName = "SystemLogs";

    /// <summary>Seconds between two writes of the queued lines. 0 = no worker (the tests write them on demand).</summary>
    public int FlushIntervalSeconds { get; set; } = 5;

    /// <summary>Lines older than this are deleted (D48).</summary>
    public int RetentionDays { get; set; } = 30;

    /// <summary>Lines waiting to be written; when full, new lines are dropped (the API never slows down for its logs).</summary>
    public int QueueCapacity { get; set; } = 10_000;
}

/// <summary>
/// Removes secrets and personal contacts from a log text before it is stored (D48): values written after
/// "password=", "token:", "secret=", "code=", "key=" (and similar), verification codes ("code 123456"), bearer tokens and
/// JWTs, email addresses (the domain is kept) and phone numbers (8 to 14 digits, spaces allowed). Dates, amounts and
/// order numbers are kept.
/// </summary>
public static partial class SecretScrubber
{
    public static string Clean(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        var cleaned = SecretValue().Replace(text, "$1=***");
        cleaned = VerificationCode().Replace(cleaned, "$1 ***");
        cleaned = Bearer().Replace(cleaned, "Bearer ***");
        cleaned = Jwt().Replace(cleaned, "***");
        cleaned = Email().Replace(cleaned, "***@$1");
        cleaned = Phone().Replace(cleaned, "***");
        return cleaned;
    }

    [GeneratedRegex(@"(?i)\b(password|passwd|pwd|secret|token|refreshtoken|code|apikey|api_key|key|otp)\s*[:=]\s*[^\s,;""'&]+")]
    private static partial Regex SecretValue();

    [GeneratedRegex(@"(?i)\b(code|otp)\s+\d{4,8}\b")]
    private static partial Regex VerificationCode();

    [GeneratedRegex(@"(?i)bearer\s+[A-Za-z0-9\-._~+/]+=*")]
    private static partial Regex Bearer();

    [GeneratedRegex(@"eyJ[A-Za-z0-9_\-]+\.[A-Za-z0-9_\-]+\.[A-Za-z0-9_\-]+")]
    private static partial Regex Jwt();

    [GeneratedRegex(@"[A-Za-z0-9._%+\-]+@([A-Za-z0-9.\-]+\.[A-Za-z]{2,})")]
    private static partial Regex Email();

    [GeneratedRegex(@"(?<![\w.:/\-])\+?(?:\d ?){7,13}\d(?![\w.:/\-])")]
    private static partial Regex Phone();
}

/// <summary>A log line waiting to be stored.</summary>
public sealed record SystemLogEntry(
    DateTimeOffset Timestamp, LogLevel Level, string Category, string Message, string? Exception, int? StoreId, string? RequestPath);

/// <summary>The in-memory queue between the loggers (any thread) and the writer (one background task).</summary>
public sealed class SystemLogQueue
{
    private readonly Channel<SystemLogEntry> _channel;

    public SystemLogQueue(IOptions<SystemLogOptions> options)
    {
        _channel = Channel.CreateBounded<SystemLogEntry>(new BoundedChannelOptions(Math.Max(100, options.Value.QueueCapacity))
        {
            FullMode = BoundedChannelFullMode.DropWrite,
            SingleReader = true,
        });
    }

    public void Enqueue(SystemLogEntry entry) => _channel.Writer.TryWrite(entry);

    public bool TryDequeue([System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out SystemLogEntry entry) =>
        _channel.Reader.TryRead(out entry);
}

/// <summary>
/// Adds a second destination to the normal ASP.NET Core logging (not a second logging system): Warning and above are
/// also queued for the SystemLogs table (D48), with the shop and the request path when there is a request. The text is
/// cleaned of secrets before it leaves the logger. EF Core and this feature's own logs are not stored (no loops).
/// </summary>
[ProviderAlias("SystemLogs")]
public sealed class SystemLogLoggerProvider : ILoggerProvider
{
    private static readonly string[] IgnoredCategories =
    [
        "Microsoft.EntityFrameworkCore",
        "CleanArchitecture.Infrastructure.Monitoring",
    ];

    private readonly SystemLogQueue _queue;
    private readonly IHttpContextAccessor _http;
    private readonly TimeProvider _time;

    public SystemLogLoggerProvider(SystemLogQueue queue, IHttpContextAccessor http, TimeProvider time)
    {
        _queue = queue;
        _http = http;
        _time = time;
    }

    public ILogger CreateLogger(string categoryName) =>
        IgnoredCategories.Any(c => categoryName.StartsWith(c, StringComparison.Ordinal))
            ? Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance
            : new SystemLogLogger(categoryName, this);

    public void Dispose()
    {
    }

    private void Write(string category, LogLevel level, string message, Exception? exception)
    {
        int? storeId = null;
        string? path = null;
        var context = _http.HttpContext;
        if (context is not null)
        {
            try
            {
                storeId = context.RequestServices?.GetService<ITenantContext>()?.StoreId;
            }
            catch (ObjectDisposedException)
            {
                // The request is over: the line is kept without its shop.
            }

            // Method and path only: query strings and bodies may hold personal data or secrets.
            path = $"{context.Request.Method} {context.Request.Path.Value}";
        }

        string? error = null;
        if (exception is not null)
        {
            var stack = exception.StackTrace?.Split('\n').Take(8).Select(l => l.Trim());
            error = SecretScrubber.Clean($"{exception.GetType().FullName}: {exception.Message}")
                    + (stack is null ? string.Empty : "\n" + string.Join('\n', stack));
        }

        _queue.Enqueue(new SystemLogEntry(_time.GetUtcNow(), level, category, SecretScrubber.Clean(message), error, storeId, path));
    }

    private sealed class SystemLogLogger : ILogger
    {
        private readonly string _category;
        private readonly SystemLogLoggerProvider _provider;

        public SystemLogLogger(string category, SystemLogLoggerProvider provider)
        {
            _category = category;
            _provider = provider;
        }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning && logLevel != LogLevel.None;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
            {
                return;
            }

            _provider.Write(_category, logLevel, formatter(state, exception), exception);
        }
    }
}

/// <summary>Writes the queued lines to the SystemLogs table and deletes the old ones (D48).</summary>
public sealed class SystemLogWriter
{
    private readonly SystemLogQueue _queue;
    private readonly IServiceScopeFactory _scopes;
    private readonly IOptions<SystemLogOptions> _options;
    private readonly TimeProvider _time;

    public SystemLogWriter(SystemLogQueue queue, IServiceScopeFactory scopes, IOptions<SystemLogOptions> options, TimeProvider time)
    {
        _queue = queue;
        _scopes = scopes;
        _options = options;
        _time = time;
    }

    /// <summary>Stores every queued line. Returns how many.</summary>
    public async Task<int> FlushAsync(CancellationToken cancellationToken)
    {
        var lines = new List<SystemLog>();
        while (lines.Count < 1000 && _queue.TryDequeue(out var entry))
        {
            lines.Add(new SystemLog(
                entry.Timestamp, entry.Level.ToString(), (int)entry.Level, entry.Category, entry.Message, entry.Exception,
                entry.StoreId, entry.RequestPath));
        }

        if (lines.Count == 0)
        {
            return 0;
        }

        using var scope = _scopes.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        context.SystemLogs.AddRange(lines);
        await context.SaveChangesAsync(cancellationToken);
        return lines.Count + await FlushAsync(cancellationToken);
    }

    /// <summary>Deletes the lines older than the retention (30 days by default).</summary>
    public async Task<int> PurgeAsync(CancellationToken cancellationToken)
    {
        var limit = _time.GetUtcNow().AddDays(-Math.Max(1, _options.Value.RetentionDays));
        using var scope = _scopes.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await context.SystemLogs.Where(l => l.Timestamp < limit).ExecuteDeleteAsync(cancellationToken);
    }
}

/// <summary>Background worker: stores the queued log lines every few seconds, purges the old ones every hour.</summary>
public sealed class SystemLogWorker : BackgroundService
{
    private readonly SystemLogWriter _writer;
    private readonly IOptions<SystemLogOptions> _options;
    private readonly ILogger<SystemLogWorker> _logger;

    public SystemLogWorker(SystemLogWriter writer, IOptions<SystemLogOptions> options, ILogger<SystemLogWorker> logger)
    {
        _writer = writer;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(1, _options.Value.FlushIntervalSeconds));
        var nextPurge = DateTimeOffset.MinValue;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await _writer.FlushAsync(stoppingToken);
                if (DateTimeOffset.UtcNow >= nextPurge)
                {
                    await _writer.PurgeAsync(stoppingToken);
                    nextPurge = DateTimeOffset.UtcNow.AddHours(1);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Not stored in SystemLogs (this category is ignored there): only the console sees it, no loop.
                _logger.LogError(ex, "Writing the system logs failed.");
            }

            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
