namespace CleanArchitecture.Domain.Enums;

public enum NotificationStatus
{
    /// <summary>Email / SMS waiting to be sent (or to be retried at NextAttemptAt).</summary>
    Pending = 1,
    Sent = 2,
    /// <summary>Every attempt failed: no more retries.</summary>
    Failed = 3
}
