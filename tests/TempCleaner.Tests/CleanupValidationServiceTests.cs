using TempCleaner.Core.Models;
using TempCleaner.Core.Services;
using Xunit;

namespace TempCleaner.Tests;

public sealed class CleanupValidationServiceTests
{
    [Fact]
    public async Task ValidateAsync_ValidatesAllSelectedFiles()
    {
        string root = Path.Combine(
            Path.GetTempPath(),
            $"TempCleaner.ValidationService.{Guid.NewGuid():N}"
        );

        Directory.CreateDirectory(root);

        try
        {
            string validPath = Path.Combine(root, "valid.tmp");
            string protectedPath = Path.Combine(root, "protected.exe");

            await File.WriteAllTextAsync(validPath, "temporary data");
            await File.WriteAllTextAsync(protectedPath, "program data");

            DateTime oldDate = DateTime.UtcNow.AddDays(-10);

            File.SetLastWriteTimeUtc(validPath, oldDate);
            File.SetLastWriteTimeUtc(protectedPath, oldDate);

            var validInfo = new FileInfo(validPath);
            var protectedInfo = new FileInfo(protectedPath);

            var selectedFiles = new[]
            {
                new ClassifiedFile(
                    new ScannedFile(
                        validInfo.FullName,
                        validInfo.Name,
                        "Test",
                        validInfo.Length,
                        validInfo.LastWriteTimeUtc
                    ),
                    CleanupCategory.PotentialCandidate,
                    "Test candidate"
                ),

                new ClassifiedFile(
                    new ScannedFile(
                        protectedInfo.FullName,
                        protectedInfo.Name,
                        "Test",
                        protectedInfo.Length,
                        protectedInfo.LastWriteTimeUtc
                    ),
                    CleanupCategory.Protected,
                    "Protected file"
                )
            };

            var provider = new FakeLocationProvider(
                new[]
                {
                    new ScanLocation("Test", root)
                }
            );

            var service = new CleanupValidationService(
                provider,
                new CleanupValidator()
            );

            IReadOnlyList<ValidatedFile> results =
                await service.ValidateAsync(selectedFiles);

            Assert.Equal(2, results.Count);

            Assert.True(
                results[0].ValidationResult.IsEligibleForConfirmation
            );

            Assert.False(
                results[1].ValidationResult.IsEligibleForConfirmation
            );
        }
        finally
        {
            Directory.Delete(root, true);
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