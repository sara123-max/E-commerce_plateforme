using System.Collections.Concurrent;
using System.Diagnostics;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Infrastructure.Data;
using CleanArchitecture.Infrastructure.Media;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Monitoring;

/// <summary>
/// Request counters per shop since the API started (D47): in memory, thread-safe, reset by a restart. No external
/// monitoring service is needed; their limits are written in <c>docs/phase-6-report.md</c>.
/// </summary>
public sealed class RequestCounter : IRequestCounter
{
    private readonly ConcurrentDictionary<int, long> _byShop = new();
    private readonly DateTimeOffset _since;
    private long _total;
    private long _withoutShop;

    public RequestCounter(TimeProvider time)
    {
        _since = time.GetUtcNow();
    }

    public void Count(int? storeId)
    {
        Interlocked.Increment(ref _total);
        if (storeId is { } id)
        {
            _byShop.AddOrUpdate(id, 1, (_, count) => count + 1);
        }
        else
        {
            Interlocked.Increment(ref _withoutShop);
        }
    }

    public RequestCounts Snapshot() =>
        new(_since, Interlocked.Read(ref _total), Interlocked.Read(ref _withoutShop), new Dictionary<int, long>(_byShop));
}

/// <summary>
/// Real measures only (D47): the API process (System.Diagnostics), the database size (PostgreSQL pg_database_size) and the
/// shop's image folder (local storage only). Anything that cannot be measured is null.
/// </summary>
public sealed class PlatformMetrics : IPlatformMetrics
{
    private static readonly TimeSpan CpuWindow = TimeSpan.FromMilliseconds(250);

    private readonly ApplicationDbContext _context;
    private readonly IFileStorage _storage;

    public PlatformMetrics(ApplicationDbContext context, IFileStorage storage)
    {
        _context = context;
        _storage = storage;
    }

    public async Task<ProcessMetrics> SampleProcessAsync(CancellationToken cancellationToken)
    {
        using var process = Process.GetCurrentProcess();

        // CPU = processor time used by this process during a short window, divided by the wall time and the cores.
        double? cpu = null;
        try
        {
            var cpuBefore = process.TotalProcessorTime;
            var watch = Stopwatch.StartNew();
            await Task.Delay(CpuWindow, cancellationToken);
            process.Refresh();
            var used = (process.TotalProcessorTime - cpuBefore).TotalMilliseconds;
            var elapsed = watch.Elapsed.TotalMilliseconds * Environment.ProcessorCount;
            cpu = elapsed > 0 ? Math.Round(Math.Clamp(used / elapsed * 100, 0, 100), 1) : null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException or System.ComponentModel.Win32Exception)
        {
            cpu = null; // not available on this system: said as unknown, never guessed
        }

        return new ProcessMetrics(
            cpu,
            (int)CpuWindow.TotalMilliseconds,
            process.WorkingSet64,
            GC.GetTotalMemory(forceFullCollection: false),
            Environment.ProcessorCount,
            new DateTimeOffset(process.StartTime.ToUniversalTime(), TimeSpan.Zero));
    }

    public async Task<long?> DatabaseSizeBytesAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await _context.Database
                .SqlQueryRaw<long>("SELECT pg_database_size(current_database()) AS \"Value\"")
                .SingleAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }

    public long? ShopStorageBytes(int storeId)
    {
        // Only the local folder can be measured here; a cloud storage would report its own usage.
        if (_storage is not LocalFileStorage local)
        {
            return null;
        }

        var folder = Path.Combine(local.RootPath, "stores", storeId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (!Directory.Exists(folder))
        {
            return 0;
        }

        try
        {
            return new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }
}
