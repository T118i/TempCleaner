
namespace TempCleaner.Core.Models;

public enum DriveStorageTrendDirection
{
    InsufficientData,
    Increasing,
    Decreasing,
    Stable
}

public sealed record DriveStorageTrend(
    string DriveName,
    DateTime StartUtc,
    DateTime EndUtc,
    int SamplesCount,
    long StartUsedBytes,
    long EndUsedBytes,
    long StartFreeBytes,
    long EndFreeBytes,
    double StartUsagePercent,
    double EndUsagePercent,
    DriveStorageTrendDirection Direction)
{
    public bool HasEnoughData => SamplesCount >= 2;

    public long UsedBytesChange =>
        EndUsedBytes - StartUsedBytes;

    public long FreeBytesChange =>
        EndFreeBytes - StartFreeBytes;

    // Diferencia expresada en puntos porcentuales.
    public double UsagePercentagePointChange =>
        EndUsagePercent - StartUsagePercent;
}
