
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TempCleaner.Core.Models;
using TempCleaner.Core.Services;
using Xunit;

namespace TempCleaner.Tests;

public sealed class DriveStorageCaptureServiceTests
{
    [Fact]
    public void CaptureAndSave_WhenProviderReturnsSnapshots_ReturnsThoseSnapshots()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var expected = new[]
            {
                CreateSnapshot("C:\\", 100_000, 40_000),
                CreateSnapshot("D:\\", 500_000, 300_000)
            };

            var provider = new FakeDriveStorageProvider(expected);
            var storageLog = new JsonLinesDriveStorageLog(root);
            var service = new DriveStorageCaptureService(provider, storageLog);

            var result = service.CaptureAndSave();

            Assert.Equal(expected, result.ToArray());
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void CaptureAndSave_WhenProviderReturnsSnapshots_PersistsThemInLog()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var expected = new[]
            {
                CreateSnapshot("C:\\", 100_000, 40_000),
                CreateSnapshot("D:\\", 500_000, 300_000)
            };

            var provider = new FakeDriveStorageProvider(expected);
            var storageLog = new JsonLinesDriveStorageLog(root);
            var service = new DriveStorageCaptureService(provider, storageLog);

            service.CaptureAndSave();

            var savedSnapshots = storageLog.ReadAll();

            Assert.Equal(expected, savedSnapshots.ToArray());
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void CaptureAndSave_WhenProviderReturnsNoSnapshots_ReturnsEmptyCollection()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var provider = new FakeDriveStorageProvider(
                Array.Empty<DriveStorageSnapshot>());

            var storageLog = new JsonLinesDriveStorageLog(root);
            var service = new DriveStorageCaptureService(provider, storageLog);

            var result = service.CaptureAndSave();

            Assert.Empty(result);
            Assert.Empty(storageLog.ReadAll());
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void CaptureAndSave_WhenProviderFails_PropagatesException()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var provider = new ThrowingDriveStorageProvider();
            var storageLog = new JsonLinesDriveStorageLog(root);
            var service = new DriveStorageCaptureService(provider, storageLog);

            var exception = Assert.Throws<InvalidOperationException>(
                () => service.CaptureAndSave());

            Assert.Equal("Error simulado.", exception.Message);
            Assert.Empty(storageLog.ReadAll());
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void Constructor_WhenProviderIsNull_ThrowsArgumentNullException()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var storageLog = new JsonLinesDriveStorageLog(root);

            Assert.Throws<ArgumentNullException>(
                () => new DriveStorageCaptureService(null!, storageLog));
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void Constructor_WhenStorageLogIsNull_ThrowsArgumentNullException()
    {
        var provider = new FakeDriveStorageProvider(
            Array.Empty<DriveStorageSnapshot>());

        Assert.Throws<ArgumentNullException>(
            () => new DriveStorageCaptureService(provider, null!));
    }

    private static DriveStorageSnapshot CreateSnapshot(
        string driveName,
        long totalBytes,
        long freeBytes)
    {
        return new DriveStorageSnapshot(
            driveName,
            new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc),
            totalBytes,
            freeBytes);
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

    private sealed class FakeDriveStorageProvider : IDriveStorageProvider
    {
        private readonly IReadOnlyList<DriveStorageSnapshot> _snapshots;

        public FakeDriveStorageProvider(
            IReadOnlyList<DriveStorageSnapshot> snapshots)
        {
            _snapshots = snapshots;
        }

        public IReadOnlyList<DriveStorageSnapshot> GetCurrentSnapshots()
        {
            return _snapshots;
        }
    }

    private sealed class ThrowingDriveStorageProvider : IDriveStorageProvider
    {
        public IReadOnlyList<DriveStorageSnapshot> GetCurrentSnapshots()
        {
            throw new InvalidOperationException("Error simulado.");
        }
    }
}
