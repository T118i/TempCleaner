using TempCleaner.Core.Models;
using TempCleaner.Core.Services;
using Xunit;

namespace TempCleaner.Tests;

public sealed class CleanupAnalysisServiceTests
{
    [Fact]
    public async Task AnalyzeAsync_ScansFilesFromProvidedLocations()
    {
        string rootPath = Path.Combine(
            Path.GetTempPath(),
            $"TempCleaner.Analysis.{Guid.NewGuid():N}"
        );

        Directory.CreateDirectory(rootPath);

        try
        {
            string filePath = Path.Combine(rootPath, "test.tmp");

            await File.WriteAllTextAsync(filePath, "12345");

            File.SetLastWriteTimeUtc(
                filePath,
                DateTime.UtcNow.AddDays(-10)
            );

            var locations = new List<ScanLocation>
            {
                new("Carpeta de prueba", rootPath)
            };

            var provider = new FakeLocationProvider(locations);

            var scanner = new TempScanner();

            var service = new CleanupAnalysisService(
                provider,
                scanner,
                new CleanupClassifier()
            );

            CleanupAnalysisReport result =
                await service.AnalyzeAsync();

            Assert.Equal(1, result.TotalFiles);
            Assert.Equal(5, result.TotalSizeBytes);
            Assert.Empty(result.Issues);

            Assert.Single(result.ClassifiedFiles);

            Assert.Equal(
                CleanupCategory.PotentialCandidate,
                result.ClassifiedFiles[0].Category
            );

            Assert.Equal(1, result.PotentialCandidateCount);

            Assert.Equal(5, result.PotentialCandidateSizeBytes);
        }
        finally
        {
            if (Directory.Exists(rootPath))
            {
                Directory.Delete(rootPath, recursive: true);
            }
        }
    }

    private sealed class FakeLocationProvider
        : ICleanupLocationProvider
    {
        private readonly IReadOnlyList<ScanLocation> _locations;

        public FakeLocationProvider(
            IReadOnlyList<ScanLocation> locations)
        {
            _locations = locations;
        }

        public IReadOnlyList<ScanLocation> GetAvailableLocations()
        {
            return _locations;
        }
    }
}