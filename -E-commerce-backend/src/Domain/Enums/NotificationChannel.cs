namespace CleanArchitecture.Domain.Enums;

/// <summary>How a notification reaches its recipient (D32). WhatsApp comes later.</summary>
public enum NotificationChannel
{
    /// <summary>Shown in the dashboard's bell; delivered as soon as it is saved.</summary>
    InApp = 1,
    Email = 2,
    Sms = 3
}
