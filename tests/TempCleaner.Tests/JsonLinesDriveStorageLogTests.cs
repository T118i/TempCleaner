
using System;
using System.Collections.Generic;
using System.IO;
using TempCleaner.Core.Models;
using TempCleaner.Core.Services;
using Xunit;

namespace TempCleaner.Tests;

public sealed class JsonLinesDriveStorageLogTests
{
    [Fact]
    public void ReadAll_WhenLogDoesNotExist_ReturnsEmptyCollection()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var storageLog = new JsonLinesDriveStorageLog(root);

            IReadOnlyList<DriveStorageSnapshot> snapshots =
                storageLog.ReadAll();

            Assert.Empty(snapshots);
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void AppendAndReadAll_WhenSnapshotIsValid_PreservesValues()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var storageLog = new JsonLinesDriveStorageLog(root);

            DateTime capturedAt = new DateTime(
                2026, 12, 18, 14, 30, 0, DateTimeKind.Utc
            );

            var snapshot = new DriveStorageSnapshot(
                "C:\\",
                capturedAt,
                110_000_000_000,
                3_000_000_000
            );

            storageLog.Append(snapshot);

            IReadOnlyList<DriveStorageSnapshot> snapshots =
                storageLog.ReadAll();

            DriveStorageSnapshot result = Assert.Single(snapshots);

            Assert.Equal("C:\\", result.DriveName);
            Assert.Equal(capturedAt, result.CapturedAtUtc);
            Assert.Equal(DateTimeKind.Utc, result.CapturedAtUtc.Kind);

            Assert.Equal(110_000_000_000, result.TotalBytes);
            Assert.Equal(3_000_000_000, result.FreeBytes);

            Assert.Equal(
                107_000_000_000,
                result.UsedBytes
            );

            Assert.Equal(
                100d * 107_000_000_000 / 110_000_000_000,
                result.UsagePercent,
                5
            );

            Assert.EndsWith(
                "storage-history.jsonl",
                storageLog.LogFilePath
            );
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void AppendAndReadAll_WhenMultipleDrivesExist_ReturnsAllSnapshots()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var storageLog = new JsonLinesDriveStorageLog(root);

            DateTime capturedAt = DateTime.UtcNow;

            var drives = new[]
            {
                new DriveStorageSnapshot(
                    "C:\\",
                    capturedAt,
                    110_000,
                    10_000
                ),

                new DriveStorageSnapshot(
                    "D:\\",
                    capturedAt.AddMinutes(1),
                    1_000_000,
                    500_000
                ),

                new DriveStorageSnapshot(
                    "E:\\",
                    capturedAt.AddMinutes(2),
                    200_000,
                    150_000
                )
            };

            foreach (DriveStorageSnapshot drive in drives)
            {
                storageLog.Append(drive);
            }

            IReadOnlyList<DriveStorageSnapshot> snapshots =
                storageLog.ReadAll();

            Assert.Equal(3, snapshots.Count);

            Assert.Equal("C:\\", snapshots[0].DriveName);
            Assert.Equal("D:\\", snapshots[1].DriveName);
            Assert.Equal("E:\\", snapshots[2].DriveName);

            // Cada medición debe conservar su espacio libre.
            Assert.Equal(10_000, snapshots[0].FreeBytes);
            Assert.Equal(500_000, snapshots[1].FreeBytes);
            Assert.Equal(150_000, snapshots[2].FreeBytes);
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void Append_WhenFreeBytesExceedTotal_ThrowsArgumentException()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var storageLog = new JsonLinesDriveStorageLog(root);

            var invalidSnapshot = new DriveStorageSnapshot(
                "C:\\",
                DateTime.UtcNow,
                1000,
                1500
            );

            Assert.Throws<ArgumentException>(
                () => storageLog.Append(invalidSnapshot)
            );

            // No debe crearse un archivo con datos inválidos.
            Assert.False(File.Exists(storageLog.LogFilePath));
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void Append_WhenTimestampIsNotUtc_ThrowsArgumentException()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var storageLog = new JsonLinesDriveStorageLog(root);

            DateTime localTimestamp = DateTime.SpecifyKind(
                DateTime.Now,
                DateTimeKind.Local
            );

            var invalidSnapshot = new DriveStorageSnapshot(
                "C:\\",
                localTimestamp,
                1000,
                500
            );

            Assert.Throws<ArgumentException>(
                () => storageLog.Append(invalidSnapshot)
            );

            Assert.False(File.Exists(storageLog.LogFilePath));
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void ReadAll_WhenLogContainsInvalidJson_ThrowsInvalidDataException()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var storageLog = new JsonLinesDriveStorageLog(root);

            string invalidContent =
                "{invalid json}" + Environment.NewLine;

            File.WriteAllText(
                storageLog.LogFilePath,
                invalidContent
            );

            InvalidDataException exception =
                Assert.Throws<InvalidDataException>(
                    () => storageLog.ReadAll()
                );

            Assert.Contains("línea 1", exception.Message);

            // El archivo original debe permanecer intacto.
            Assert.Equal(
                invalidContent,
                File.ReadAllText(storageLog.LogFilePath)
            );
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void ReadAll_WhenLogContainsBlankLines_SkipsThem()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var storageLog = new JsonLinesDriveStorageLog(root);

            var snapshot = new DriveStorageSnapshot(
                "D:\\",
                DateTime.UtcNow,
                500_000,
                200_000
            );

            storageLog.Append(snapshot);

            File.AppendAllText(
                storageLog.LogFilePath,
                Environment.NewLine + Environment.NewLine
            );

            IReadOnlyList<DriveStorageSnapshot> snapshots =
                storageLog.ReadAll();

            Assert.Single(snapshots);

            Assert.Equal(
                "D:\\",
                snapshots[0].DriveName
            );
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    private static string CreateTemporaryDirectory()
    {
        string path = Path.Combine(
            Path.GetTempPath(),
            $"TempCleaner.StorageLogTests.{Guid.NewGuid():N}"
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
