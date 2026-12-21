
using System;
using TempCleaner.Core.Models;
using TempCleaner.Core.Services;
using Xunit;

namespace TempCleaner.Tests;

public sealed class DriveStorageAlertServiceTests
{
    private readonly DriveStorageAlertService _service = new();

    [Fact]
    public void Evaluate_WhenUsageIsBelow75_ReturnsNoAlerts()
    {
        var snapshots = new[]
        {
            CreateSnapshot("C:\\", 100_000, 25_010)
        };

        var alerts = _service.Evaluate(snapshots);

        Assert.Empty(alerts);
    }

    [Fact]
    public void Evaluate_WhenUsageIsExactly75_ReturnsWarning()
    {
        var snapshots = new[]
        {
            CreateSnapshot("C:\\", 100_000, 25_000)
        };

        var alerts = _service.Evaluate(snapshots);

        var alert = Assert.Single(alerts);

        Assert.Equal(DriveStorageAlertLevel.Warning, alert.Level);
        Assert.Equal(75d, alert.UsagePercent);
    }

    [Fact]
    public void Evaluate_WhenUsageIsBelow90_ReturnsWarning()
    {
        var snapshots = new[]
        {
            CreateSnapshot("C:\\", 100_000, 10_010)
        };

        var alerts = _service.Evaluate(snapshots);

        var alert = Assert.Single(alerts);

        Assert.Equal(DriveStorageAlertLevel.Warning, alert.Level);
    }

    [Fact]
    public void Evaluate_WhenUsageIsExactly90_ReturnsCritical()
    {
        var snapshots = new[]
        {
            CreateSnapshot("C:\\", 100_000, 10_000)
        };

        var alerts = _service.Evaluate(snapshots);

        var alert = Assert.Single(alerts);

        Assert.Equal(DriveStorageAlertLevel.Critical, alert.Level);
        Assert.Equal(90d, alert.UsagePercent);
    }

    [Fact]
    public void Evaluate_WhenUsageIsAbove90_ReturnsCritical()
    {
        var snapshots = new[]
        {
            CreateSnapshot("C:\\", 100_000, 2_000)
        };

        var alerts = _service.Evaluate(snapshots);

        var alert = Assert.Single(alerts);

        Assert.Equal(DriveStorageAlertLevel.Critical, alert.Level);
    }

    [Fact]
    public void Evaluate_WhenSeveralDrivesHaveAlerts_OrdersByUsageDescending()
    {
        var snapshots = new[]
        {
            CreateSnapshot("C:\\", 100_000, 25_000),
            CreateSnapshot("D:\\", 100_000, 10_000),
            CreateSnapshot("E:\\", 100_000, 15_000)
        };

        var alerts = _service.Evaluate(snapshots);

        Assert.Equal(3, alerts.Count);
        Assert.Equal("D:\\", alerts[0].DriveName);
        Assert.Equal("E:\\", alerts[1].DriveName);
        Assert.Equal("C:\\", alerts[2].DriveName);
    }

    [Fact]
    public void Evaluate_WhenSnapshotsAreEmpty_ReturnsEmptyCollection()
    {
        var alerts = _service.Evaluate(
            Array.Empty<DriveStorageSnapshot>());

        Assert.Empty(alerts);
    }

    [Fact]
    public void Evaluate_WhenSnapshotsAreNull_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(
            () => _service.Evaluate(null!));
    }

    private static DriveStorageSnapshot CreateSnapshot(
        string driveName,
        long totalBytes,
        long freeBytes)
    {
        return new DriveStorageSnapshot(
            driveName,
            new DateTime(
                2026, 12, 19, 10, 0, 0,
                DateTimeKind.Utc),
            totalBytes,
            freeBytes);
    }
}
