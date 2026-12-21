
using System;
using System.IO;
using System.Linq;
using TempCleaner.Core.Models;
using TempCleaner.Core.Services;
using Xunit;

namespace TempCleaner.Tests;

public sealed class DriveStorageHistoryRangeTests
{
    [Fact]
    public void GetHistoryForDrive_WithDateRange_ReturnsSnapshotsInsideRange()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var log = new JsonLinesDriveStorageLog(root);
            var service = new DriveStorageHistoryService(log);

            DateTime start = new(
                2026, 12, 15, 0, 0, 0, DateTimeKind.Utc);

            DateTime middle = start.AddHours(12);
            DateTime end = start.AddDays(1);

            log.Append(CreateSnapshot("C:\\", start.AddTicks(-1)));
            log.Append(CreateSnapshot("C:\\", end));
            log.Append(CreateSnapshot("D:\\", middle));
            log.Append(CreateSnapshot("C:\\", middle));
            log.Append(CreateSnapshot("C:\\", start));
            log.Append(CreateSnapshot("C:\\", end.AddTicks(1)));

            var history = service.GetHistoryForDrive(
                "c:\\", start, end);

            Assert.Equal(3, history.Count);

            Assert.Equal(
                new[] { start, middle, end },
                history.Select(item => item.CapturedAtUtc).ToArray());
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void GetHistoryForDrive_WithDateRange_ReturnsEmptyWhenNoSnapshotsMatch()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var log = new JsonLinesDriveStorageLog(root);
            var service = new DriveStorageHistoryService(log);

            DateTime date = new(
                2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);

            log.Append(CreateSnapshot("C:\\", date));

            var history = service.GetHistoryForDrive(
                "C:\\",
                date.AddDays(1),
                date.AddDays(2));

            Assert.Empty(history);
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void GetHistoryForDrive_WhenFromDateIsNotUtc_ThrowsArgumentException()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var service = new DriveStorageHistoryService(
                new JsonLinesDriveStorageLog(root));

            DateTime date = new(
                2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);

            DateTime localDate =
                DateTime.SpecifyKind(date, DateTimeKind.Local);

            Assert.Throws<ArgumentException>(() =>
                service.GetHistoryForDrive(
                    "C:\\", localDate, date.AddDays(1)));
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void GetHistoryForDrive_WhenToDateIsNotUtc_ThrowsArgumentException()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var service = new DriveStorageHistoryService(
                new JsonLinesDriveStorageLog(root));

            DateTime date = new(
                2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);

            DateTime localDate =
                DateTime.SpecifyKind(date, DateTimeKind.Local);

            Assert.Throws<ArgumentException>(() =>
                service.GetHistoryForDrive(
                    "C:\\", date, localDate.AddDays(1)));
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void GetHistoryForDrive_WhenStartIsAfterEnd_ThrowsArgumentException()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var service = new DriveStorageHistoryService(
                new JsonLinesDriveStorageLog(root));

            DateTime start = new(
                2026, 12, 16, 10, 0, 0, DateTimeKind.Utc);

            DateTime end = start.AddDays(-1);

            Assert.Throws<ArgumentException>(() =>
                service.GetHistoryForDrive("C:\\", start, end));
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    private static DriveStorageSnapshot CreateSnapshot(
        string driveName,
        DateTime capturedAtUtc)
    {
        return new DriveStorageSnapshot(
            driveName,
            capturedAtUtc,
            100_000,
            40_000);
    }

    private static string CreateTemporaryDirectory()
    {
        string path = Path.Combine(
            Path.GetTempPath(),
            $"TempCleaner-Test-{Guid.NewGuid():N}");

        Directory.CreateDirectory(path);

        return path;
    }

    private static void DeleteTestDirectory(string path)
    {
        if (Directory.Exists(path))
            Directory.Delete(path, recursive: true);
    }
}
