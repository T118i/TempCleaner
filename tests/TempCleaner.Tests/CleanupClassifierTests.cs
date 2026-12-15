using TempCleaner.Core.Models;
using TempCleaner.Core.Services;
using Xunit;

namespace TempCleaner.Tests;

public sealed class CleanupClassifierTests
{
    [Fact]
    public void Classify_OldTemporaryFile_ReturnsPotentialCandidate()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            DateTime now = DateTime.UtcNow;

            var file = CreateFile(
                Path.Combine(root, "old.tmp"),
                now.AddDays(-10)
            );

            var classifier = new CleanupClassifier();

            var locations = new[]
            {
                new ScanLocation("Test", root)
            };

            var result = classifier.Classify(
                new[] { file },
                locations,
                now
            );

            Assert.Equal(
                CleanupCategory.PotentialCandidate,
                Assert.Single(result).Category
            );
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Classify_RecentTemporaryFile_ReturnsReviewRequired()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            DateTime now = DateTime.UtcNow;

            var file = CreateFile(
                Path.Combine(root, "recent.tmp"),
                now.AddDays(-2)
            );

            var classifier = new CleanupClassifier();

            var locations = new[]
            {
                new ScanLocation("Test", root)
            };

            var result = classifier.Classify(
                new[] { file },
                locations,
                now
            );

            Assert.Equal(
                CleanupCategory.ReviewRequired,
                Assert.Single(result).Category
            );
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Classify_FileOutsideApprovedLocation_ReturnsProtected()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            DateTime now = DateTime.UtcNow;

            var file = CreateFile(
                Path.Combine(
                    Path.GetTempPath(),
                    $"outside-{Guid.NewGuid():N}.tmp"
                ),
                now.AddDays(-10)
            );

            var classifier = new CleanupClassifier();

            var locations = new[]
            {
                new ScanLocation("Test", root)
            };

            var result = classifier.Classify(
                new[] { file },
                locations,
                now
            );

            Assert.Equal(
                CleanupCategory.Protected,
                Assert.Single(result).Category
            );
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Classify_ExecutableFile_ReturnsProtected()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            DateTime now = DateTime.UtcNow;

            var file = CreateFile(
                Path.Combine(root, "program.exe"),
                now.AddDays(-30)
            );

            var classifier = new CleanupClassifier();

            var locations = new[]
            {
                new ScanLocation("Test", root)
            };

            var result = classifier.Classify(
                new[] { file },
                locations,
                now
            );

            Assert.Equal(
                CleanupCategory.Protected,
                Assert.Single(result).Category
            );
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
            $"TempCleaner.Classifier.{Guid.NewGuid():N}"
        );

        Directory.CreateDirectory(path);

        return path;
    }

    private static ScannedFile CreateFile(
        string path,
        DateTime lastModifiedUtc)
    {
        return new ScannedFile(
            path,
            Path.GetFileName(path),
            "Test",
            100,
            lastModifiedUtc
        );
    }
}