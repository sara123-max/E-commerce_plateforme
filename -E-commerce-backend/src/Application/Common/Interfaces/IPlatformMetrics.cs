namespace CleanArchitecture.Application.Common.Interfaces;

/// <summary>
/// The API process, measured (US-062, D47). <see cref="CpuUsagePercent"/> is the process's CPU use over a short window
/// (all cores = 100 %), null when it could not be measured. Nothing here is per shop: one process serves every shop.
/// </summary>
public sealed record ProcessMetrics(
    double? CpuUsagePercent, int CpuSampleMilliseconds, long WorkingSetBytes, long ManagedMemoryBytes, int ProcessorCount,
    DateTimeOffset StartedAt);

/// <summary>Requests counted since <see cref="Since"/> (the API start; kept in memory, reset by a restart).</summary>
public sealed record RequestCounts(DateTimeOffset Since, long Total, long WithoutShop, IReadOnlyDictionary<int, long> ByShop);

/// <summary>Counts the API requests, per shop (called by the Web layer after the tenant resolution).</summary>
public interface IRequestCounter
{
    void Count(int? storeId);

    RequestCounts Snapshot();
}

/// <summary>Real measures of the platform (D47). Every value is measured or null — never estimated.</summary>
public interface IPlatformMetrics
{
    Task<ProcessMetrics> SampleProcessAsync(CancellationToken cancellationToken);

    /// <summary>Size of the whole PostgreSQL database, or null when it cannot be read.</summary>
    Task<long?> DatabaseSizeBytesAsync(CancellationToken cancellationToken);

    /// <summary>Size of the shop's uploaded files, or null when the file storage cannot be measured (e.g. a cloud storage).</summary>
    long? ShopStorageBytes(int storeId);
}
