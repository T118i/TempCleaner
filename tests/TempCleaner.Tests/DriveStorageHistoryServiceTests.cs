
using System;
using System.IO;
using System.Linq;
using TempCleaner.Core.Models;
using TempCleaner.Core.Services;
using Xunit;

namespace TempCleaner.Tests;

public sealed class DriveStorageHistoryServiceTests
{
    [Fact]
    public void GetHistory_WhenLogContainsSnapshots_ReturnsChronologicalOrder()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var storageLog = new JsonLinesDriveStorageLog(root);
            var service = new DriveStorageHistoryService(storageLog);

            DateTime firstDate = new DateTime(
                2026, 12, 16, 10, 0, 0, DateTimeKind.Utc
            );

            DateTime secondDate = firstDate.AddDays(1);
            DateTime thirdDate = firstDate.AddDays(2);

            // Guardar intencionalmente en un orden desordenado.
            storageLog.Append(CreateSnapshot(
                "C:\\", thirdDate, 100_000, 20_000
            ));

            storageLog.Append(CreateSnapshot(
                "D:\\", firstDate, 500_000, 300_000
            ));

            storageLog.Append(CreateSnapshot(
                "C:\\", firstDate, 100_000, 40_000
            ));

            storageLog.Append(CreateSnapshot(
                "C:\\", secondDate, 100_000, 30_000
            ));

            var history = service.GetHistory();

            Assert.Equal(4, history.Count);

            Assert.Equal(
                new[]
                {
                    firstDate,
                    firstDate,
                    secondDate,
                    thirdDate
                },
                history.Select(item => item.CapturedAtUtc).ToArray()
            );
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void GetHistoryForDrive_FiltersSnapshotsAndOrdersThem()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var storageLog = new JsonLinesDriveStorageLog(root);
            var service = new DriveStorageHistoryService(storageLog);

            DateTime firstDate = new DateTime(
                2026, 12, 16, 10, 0, 0, DateTimeKind.Utc
            );

            storageLog.Append(CreateSnapshot(
                "C:\\", firstDate.AddDays(2), 100_000, 20_000
            ));

            storageLog.Append(CreateSnapshot(
                "D:\\", firstDate, 500_000, 300_000
            ));

            storageLog.Append(CreateSnapshot(
                "C:\\", firstDate, 100_000, 40_000
            ));

            var history = service.GetHistoryForDrive("c:\\");

            Assert.Equal(2, history.Count);

            Assert.All(
                history,
                snapshot => Assert.Equal(
                    "C:\\",
                    snapshot.DriveName,
                    ignoreCase: true
                )
            );

            Assert.Equal(
                firstDate,
                history[0].CapturedAtUtc
            );

            Assert.Equal(
                firstDate.AddDays(2),
                history[1].CapturedAtUtc
            );
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void GetLatestSnapshots_ReturnsNewestSnapshotPerDrive()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var storageLog = new JsonLinesDriveStorageLog(root);
            var service = new DriveStorageHistoryService(storageLog);

            DateTime firstDate = new DateTime(
                2026, 12, 16, 10, 0, 0, DateTimeKind.Utc
            );

            // Guardar mediciones de C: y D: en distintos momentos.
            storageLog.Append(CreateSnapshot(
                "C:\\", firstDate, 100_000, 40_000
            ));

            storageLog.Append(CreateSnapshot(
                "D:\\", firstDate, 500_000, 300_000
            ));

            storageLog.Append(CreateSnapshot(
                "C:\\", firstDate.AddDays(1), 100_000, 25_000
            ));

            storageLog.Append(CreateSnapshot(
                "D:\\", firstDate.AddDays(1), 500_000, 250_000
            ));

            var latest = service.GetLatestSnapshots();

            Assert.Equal(2, latest.Count);

            // Las unidades se devuelven ordenadas por nombre.
            Assert.Equal("C:\\", latest[0].DriveName);
            Assert.Equal("D:\\", latest[1].DriveName);

            Assert.Equal(
                25_000,
                latest[0].FreeBytes
            );

            Assert.Equal(
                250_000,
                latest[1].FreeBytes
            );

            Assert.Equal(
                firstDate.AddDays(1),
                latest[0].CapturedAtUtc
            );

            Assert.Equal(
                firstDate.AddDays(1),
                latest[1].CapturedAtUtc
            );
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void GetHistory_WhenLogDoesNotExist_ReturnsEmptyCollection()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var storageLog = new JsonLinesDriveStorageLog(root);
            var service = new DriveStorageHistoryService(storageLog);

            var history = service.GetHistory();

            Assert.Empty(history);
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void GetHistoryForDrive_WhenDriveDoesNotExist_ReturnsEmptyCollection()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var storageLog = new JsonLinesDriveStorageLog(root);
            var service = new DriveStorageHistoryService(storageLog);

            storageLog.Append(CreateSnapshot(
                "C:\\",
                DateTime.UtcNow,
                100_000,
                40_000
            ));

            var history = service.GetHistoryForDrive("Z:\\");

            Assert.Empty(history);
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void GetHistoryForDrive_WhenDriveNameIsInvalid_ThrowsArgumentException(
        string driveName)
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var storageLog = new JsonLinesDriveStorageLog(root);
            var service = new DriveStorageHistoryService(storageLog);

            Assert.Throws<ArgumentException>(
                () => service.GetHistoryForDrive(driveName)
            );
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    private static DriveStorageSnapshot CreateSnapshot(
        string driveName,
        DateTime capturedAtUtc,
        long totalBytes,
        long freeBytes)
    {
        return new DriveStorageSnapshot(
            driveName,
            capturedAtUtc,
            totalBytes,
            freeBytes
        );
    }

    private static string CreateTemporaryDirectory()
    {
        string path = Path.Combine(
            Path.GetTempPath(),
            $"TempCleaner.StorageHistoryTests.{Guid.NewGuid():N}"
        );

        Directory.CreateDirectory(path);

        return path;
    }

    private static void DeleteTestDirectory(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }
}
