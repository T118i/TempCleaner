
using TempCleaner.Core.Models;
using TempCleaner.Core.Services;
using Xunit;

namespace TempCleaner.Tests;

public sealed class CleanupValidatorTests
{
    [Fact]
    public void ValidateForConfirmation_OldTemporaryFile_PassesChecks()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            DateTime now = DateTime.UtcNow;

            ClassifiedFile candidate = CreateCandidate(
                root,
                "old.tmp",
                "temporary data",
                now.AddDays(-10)
            );

            var validator = new CleanupValidator();

            var result = validator.ValidateForConfirmation(
                candidate,
                CreateLocations(root),
                now
            );

            Assert.True(result.IsEligibleForConfirmation);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void ValidateForConfirmation_MissingFile_IsRejected()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            ClassifiedFile candidate = CreateCandidate(
                root,
                "missing.tmp",
                "temporary data",
                DateTime.UtcNow.AddDays(-10)
            );

            File.Delete(candidate.File.FullPath);

            var validator = new CleanupValidator();

            var result = validator.ValidateForConfirmation(
                candidate,
                CreateLocations(root)
            );

            Assert.False(result.IsEligibleForConfirmation);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void ValidateForConfirmation_ChangedSize_IsRejected()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            ClassifiedFile candidate = CreateCandidate(
                root,
                "changed.tmp",
                "original",
                DateTime.UtcNow.AddDays(-10)
            );

            File.WriteAllText(
                candidate.File.FullPath,
                "different and longer content"
            );

            var validator = new CleanupValidator();

            var result = validator.ValidateForConfirmation(
                candidate,
                CreateLocations(root)
            );

            Assert.False(result.IsEligibleForConfirmation);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void ValidateForConfirmation_ChangedTimestamp_IsRejected()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            ClassifiedFile candidate = CreateCandidate(
                root,
                "changed-time.tmp",
                "temporary data",
                DateTime.UtcNow.AddDays(-10)
            );

            File.SetLastWriteTimeUtc(
                candidate.File.FullPath,
                DateTime.UtcNow.AddDays(-8)
            );

            var validator = new CleanupValidator();

            var result = validator.ValidateForConfirmation(
                candidate,
                CreateLocations(root)
            );

            Assert.False(result.IsEligibleForConfirmation);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void ValidateForConfirmation_RecentFile_IsRejected()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            DateTime now = DateTime.UtcNow;

            ClassifiedFile candidate = CreateCandidate(
                root,
                "recent.tmp",
                "temporary data",
                now.AddDays(-2)
            );

            var validator = new CleanupValidator();

            var result = validator.ValidateForConfirmation(
                candidate,
                CreateLocations(root),
                now
            );

            Assert.False(result.IsEligibleForConfirmation);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void ValidateForConfirmation_OutsideLocation_IsRejected()
    {
        string root = CreateTemporaryDirectory();
        string outsideRoot = CreateTemporaryDirectory();

        try
        {
            ClassifiedFile candidate = CreateCandidate(
                outsideRoot,
                "outside.tmp",
                "temporary data",
                DateTime.UtcNow.AddDays(-10)
            );

            var validator = new CleanupValidator();

            var result = validator.ValidateForConfirmation(
                candidate,
                CreateLocations(root)
            );

            Assert.False(result.IsEligibleForConfirmation);
        }
        finally
        {
            Directory.Delete(root, true);
            Directory.Delete(outsideRoot, true);
        }
    }

    [Fact]
    public void ValidateForConfirmation_ProtectedFile_IsRejected()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            ClassifiedFile protectedFile = CreateCandidate(
                root,
                "program.exe",
                "executable data",
                DateTime.UtcNow.AddDays(-30),
                CleanupCategory.Protected
            );

            var validator = new CleanupValidator();

            var result = validator.ValidateForConfirmation(
                protectedFile,
                CreateLocations(root)
            );

            Assert.False(result.IsEligibleForConfirmation);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void ValidateForConfirmation_NonTemporaryExtension_IsRejected()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            ClassifiedFile candidate = CreateCandidate(
                root,
                "document.txt",
                "document data",
                DateTime.UtcNow.AddDays(-30)
            );

            var validator = new CleanupValidator();

            var result = validator.ValidateForConfirmation(
                candidate,
                CreateLocations(root)
            );

            Assert.False(result.IsEligibleForConfirmation);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void ValidateForConfirmation_LockedFile_IsRejected()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            ClassifiedFile candidate = CreateCandidate(
                root,
                "locked.tmp",
                "temporary data",
                DateTime.UtcNow.AddDays(-10)
            );

            using (var lockedStream = new FileStream(
                candidate.File.FullPath,
                FileMode.Open,
                FileAccess.ReadWrite,
                FileShare.None))
            {
                var validator = new CleanupValidator();

                var result = validator.ValidateForConfirmation(
                    candidate,
                    CreateLocations(root)
                );

                Assert.False(result.IsEligibleForConfirmation);
            }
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
            $"TempCleaner.Validation.{Guid.NewGuid():N}"
        );

        Directory.CreateDirectory(path);

        return path;
    }

    private static IReadOnlyList<ScanLocation> CreateLocations(string root)
    {
        return new[]
        {
            new ScanLocation("Test", root)
        };
    }

    private static ClassifiedFile CreateCandidate(
        string root,
        string fileName,
        string content,
        DateTime modifiedUtc,
        CleanupCategory category = CleanupCategory.PotentialCandidate)
    {
        string path = Path.Combine(root, fileName);

        File.WriteAllText(path, content);

        File.SetLastWriteTimeUtc(path, modifiedUtc);

        var info = new FileInfo(path);

        return new ClassifiedFile(
            new ScannedFile(
                info.FullName,
                info.Name,
                "Test",
                info.Length,
                info.LastWriteTimeUtc
            ),
            category,
            "Test classification"
        );
    }
}
