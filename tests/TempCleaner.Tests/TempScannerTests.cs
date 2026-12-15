using TempCleaner.Core.Models;
using TempCleaner.Core.Services;
using Xunit;

namespace TempCleaner.Tests;

public sealed class TempScannerTests
{
    [Fact]
    public async Task ScanAsync_FindsFilesAndCalculatesTotalSize()
    {
        string rootPath = Path.Combine(
            Path.GetTempPath(),
            $"TempCleaner.Tests.{Guid.NewGuid():N}"
        );

        Directory.CreateDirectory(rootPath);

        try
        {
            string nestedPath = Path.Combine(rootPath, "Nested");

            Directory.CreateDirectory(nestedPath);

            string firstFile = Path.Combine(rootPath, "first.tmp");
            string secondFile = Path.Combine(nestedPath, "second.tmp");

            await File.WriteAllTextAsync(firstFile, "12345");
            await File.WriteAllTextAsync(secondFile, "1234567");

            long expectedSize =
                new FileInfo(firstFile).Length +
                new FileInfo(secondFile).Length;

            var scanner = new TempScanner();

            var locations = new[]
            {
                new ScanLocation("Carpeta de prueba", rootPath)
            };

            ScanResult result = await scanner.ScanAsync(locations);

            Assert.Equal(2, result.TotalFiles);
            Assert.Equal(expectedSize, result.TotalSizeBytes);
            Assert.Empty(result.Issues);
        }
        finally
        {
            if (Directory.Exists(rootPath))
            {
                Directory.Delete(rootPath, recursive: true);
            }
        }
    }

    [Fact]
    public async Task ScanAsync_ReportsMissingDirectory()
    {
        string missingPath = Path.Combine(
            Path.GetTempPath(),
            $"TempCleaner.Missing.{Guid.NewGuid():N}"
        );

        var scanner = new TempScanner();

        var locations = new[]
        {
            new ScanLocation("Carpeta inexistente", missingPath)
        };

        ScanResult result = await scanner.ScanAsync(locations);

        Assert.Empty(result.Files);
        Assert.Single(result.Issues);
    }

    [Fact]
    public async Task ScanAsync_CapturesFileIdentityOnWindows()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        string rootPath = Path.Combine(
            Path.GetTempPath(),
            $"TempCleaner.Identity.{Guid.NewGuid():N}"
        );

        Directory.CreateDirectory(rootPath);

        try
        {
            string filePath = Path.Combine(rootPath, "identity.tmp");

            await File.WriteAllTextAsync(
                filePath,
                "identity test content"
            );

            var scanner = new TempScanner();

            var locations = new[]
            {
                new ScanLocation("Identity Test", rootPath)
            };

            ScanResult result = await scanner.ScanAsync(locations);

            ScannedFile file = Assert.Single(result.Files);

            Assert.NotNull(file.Identity);

            Assert.True(file.Identity!.LinkCount >= 1);

            Assert.True(file.Identity.FileIndex != 0);

            Assert.Equal(
                new FileInfo(filePath).Length,
                file.SizeBytes
            );
        }
        finally
        {
            if (Directory.Exists(rootPath))
            {
                Directory.Delete(rootPath, recursive: true);
            }
        }
    }
}