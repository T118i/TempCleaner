
namespace TempCleaner.Core.Models;

public sealed record DriveStorageSnapshot(
    string DriveName,
    DateTime CapturedAtUtc,
    long TotalBytes,
    long FreeBytes
)
{
    public long UsedBytes =>
        Math.Clamp(
            TotalBytes - FreeBytes,
            0,
            TotalBytes
        );

    public double UsagePercent =>
        TotalBytes <= 0
            ? 0
            : UsedBytes * 100d / TotalBytes;

    public string UsageLabel =>
        $"{UsagePercent:0.0}%";
}
