
namespace TempCleaner.Core.Models;

public enum DriveStorageAlertLevel
{
    Warning,
    Critical
}

public sealed record DriveStorageAlert(
    string DriveName,
    DriveStorageAlertLevel Level,
    double UsagePercent,
    string Message
);
