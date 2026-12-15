
using TempCleaner.Core.Models;
using TempCleaner.Core.Services;
using Xunit;

namespace TempCleaner.Tests;

public sealed class CleanupPlanServiceTests
{
    [Fact]
    public async Task CreateDryRunAsync_SeparatesEligibleAndRejectedFiles()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            DateTime oldDate = DateTime.UtcNow.AddDays(-10);

            ClassifiedFile candidate = CreateClassifiedFile(
                root,
                "candidate.tmp",
                "temporary content",
                oldDate,
                CleanupCategory.PotentialCandidate
            );

            ClassifiedFile protectedFile = CreateClassifiedFile(
                root,
                "program.exe",
                "protected content",
                oldDate,
                CleanupCategory.Protected
            );

            var locationProvider = new FakeLocationProvider(
                new[]
                {
                    new ScanLocation("Test", root)
                }
            );

            var validationService = new CleanupValidationService(
                locationProvider,
                new CleanupValidator()
            );

            var planService = new CleanupPlanService(
                validationService
            );

            CleanupPlan plan = await planService.CreateDryRunAsync(
                new[] { candidate, protectedFile }
            );

            Assert.Equal(2, plan.SelectedCount);
            Assert.Equal(1, plan.EligibleCount);
            Assert.Equal(1, plan.RejectedCount);

            Assert.Equal(
                candidate.File.SizeBytes,
                plan.EstimatedBytes
            );

            Assert.True(plan.IsDryRun);

            // Comprobar que Dry Run no elimina ningún archivo.
            Assert.True(File.Exists(candidate.File.FullPath));
            Assert.True(File.Exists(protectedFile.File.FullPath));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task CreateDryRunAsync_EmptySelection_ReturnsEmptyPlan()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var locationProvider = new FakeLocationProvider(
                new[]
                {
                    new ScanLocation("Test", root)
                }
            );

            var validationService = new CleanupValidationService(
                locationProvider,
                new CleanupValidator()
            );

            var planService = new CleanupPlanService(
                validationService
            );

            CleanupPlan plan = await planService.CreateDryRunAsync(
                Array.Empty<ClassifiedFile>()
            );

            Assert.Equal(0, plan.SelectedCount);
            Assert.Equal(0, plan.EligibleCount);
            Assert.Equal(0, plan.RejectedCount);
            Assert.Equal(0, plan.EstimatedBytes);
            Assert.True(plan.IsDryRun);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static string CreateTemporaryDirectory()
    {
        string path = Path.Combine(
            Path.GetTempPath(),
            $"TempCleaner.Plan.{Guid.NewGuid():N}"
        );

        Directory.CreateDirectory(path);

        return path;
    }

    private static ClassifiedFile CreateClassifiedFile(
        string root,
        string fileName,
        string content,
        DateTime modifiedUtc,
        CleanupCategory category)
    {
        string path = Path.Combine(root, fileName);

        File.WriteAllText(path, content);

        File.SetLastWriteTimeUtc(path, modifiedUtc);

        var info = new FileInfo(path);

        var scannedFile = new ScannedFile(
            info.FullName,
            info.Name,
            "Test",
            info.Length,
            info.LastWriteTimeUtc
        );

        return new ClassifiedFile(
            scannedFile,
            category,
            "Test classification"
        );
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
