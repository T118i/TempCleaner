
using System;
using TempCleaner.Core.Models;
using TempCleaner.Core.Services;
using Xunit;

namespace TempCleaner.Tests;

public sealed class DriveStorageTrendServiceTests
{
    private readonly DriveStorageTrendService _service = new();

    [Fact]
    public void Analyze_WhenUsageIncreases_ReturnsIncreasingTrend()
    {
        var snapshots = new[]
        {
            CreateSnapshot("C:\\", 70_000, 100),
            CreateSnapshot("C:\\", 50_000, 200)
        };

        var trend = _service.Analyze(snapshots);

        Assert.Equal(DriveStorageTrendDirection.Increasing, trend.Direction);
        Assert.Equal(2, trend.SamplesCount);
        Assert.Equal(20_000L, trend.UsedBytesChange);
        Assert.Equal(-20_000L, trend.FreeBytesChange);
        Assert.Equal(20d, trend.UsagePercentagePointChange);
        Assert.True(trend.HasEnoughData);
    }

    [Fact]
    public void Analyze_WhenUsageDecreases_ReturnsDecreasingTrend()
    {
        var snapshots = new[]
        {
            CreateSnapshot("C:\\", 40_000, 100),
            CreateSnapshot("C:\\", 60_000, 200)
        };

        var trend = _service.Analyze(snapshots);

        Assert.Equal(DriveStorageTrendDirection.Decreasing, trend.Direction);
        Assert.Equal(-20_000L, trend.UsedBytesChange);
        Assert.Equal(20_000L, trend.FreeBytesChange);
        Assert.Equal(-20d, trend.UsagePercentagePointChange);
    }

    [Fact]
    public void Analyze_WhenUsageDoesNotChange_ReturnsStableTrend()
    {
        var snapshots = new[]
        {
            CreateSnapshot("C:\\", 40_000, 100),
            CreateSnapshot("C:\\", 40_000, 200)
        };

        var trend = _service.Analyze(snapshots);

        Assert.Equal(DriveStorageTrendDirection.Stable, trend.Direction);
        Assert.Equal(0L, trend.UsedBytesChange);
        Assert.Equal(0L, trend.FreeBytesChange);
        Assert.Equal(0d, trend.UsagePercentagePointChange);
    }

    [Fact]
    public void Analyze_WhenOnlyOneSnapshot_ReturnsInsufficientData()
    {
        var snapshots = new[]
        {
            CreateSnapshot("C:\\", 40_000, 100)
        };

        var trend = _service.Analyze(snapshots);

        Assert.Equal(
            DriveStorageTrendDirection.InsufficientData,
            trend.Direction);

        Assert.False(trend.HasEnoughData);
        Assert.Equal(1, trend.SamplesCount);
        Assert.Equal(0L, trend.UsedBytesChange);
    }

    [Fact]
    public void Analyze_WhenHistoryIsEmpty_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(
            () => _service.Analyze(
                Array.Empty<DriveStorageSnapshot>()));
    }

    [Fact]
    public void Analyze_WhenDrivesAreDifferent_ThrowsArgumentException()
    {
        var snapshots = new[]
        {
            CreateSnapshot("C:\\", 40_000, 100),
            CreateSnapshot("D:\\", 30_000, 200)
        };

        Assert.Throws<ArgumentException>(
            () => _service.Analyze(snapshots));
    }

    [Fact]
    public void Analyze_WhenDateIsNotUtc_ThrowsArgumentException()
    {
        DateTime date = new(
            2026, 12, 19, 10, 0, 0,
            DateTimeKind.Utc);

        var snapshot = new DriveStorageSnapshot(
            "C:\\",
            DateTime.SpecifyKind(date, DateTimeKind.Local),
            100_000,
            40_000);

        Assert.Throws<ArgumentException>(
            () => _service.Analyze(new[] { snapshot }));
    }


    [Fact]
    public void Analyze_WhenSnapshotsAreUnordered_UsesChronologicalOrder()
    {
        var first = CreateSnapshot("C:\\", 70_000, 100);
        var last = CreateSnapshot("C:\\", 50_000, 200);

        var trend = _service.Analyze(new[] { last, first });

        Assert.Equal(first.CapturedAtUtc, trend.StartUtc);
        Assert.Equal(last.CapturedAtUtc, trend.EndUtc);
        Assert.Equal(
            DriveStorageTrendDirection.Increasing,
            trend.Direction);
    }


    private static DriveStorageSnapshot CreateSnapshot(
        string driveName,
        long freeBytes,
        int hoursAfterStart)
    {
        DateTime baseDateUtc = new(
            2026, 12, 19, 0, 0, 0,
            DateTimeKind.Utc);

        return new DriveStorageSnapshot(
            driveName,
            baseDateUtc.AddHours(hoursAfterStart),
            100_000,
            freeBytes);
    }
}
