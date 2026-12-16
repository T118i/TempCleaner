
using TempCleaner.Core.Models;
using TempCleaner.Core.Services;
using Xunit;

namespace TempCleaner.Tests;

public sealed class CleanupExecutionServiceTests
{
    [Fact]
    public async Task ExecuteAsync_WithoutConfirmation_DoesNotDeleteFiles()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            ValidatedFile candidate = CreateValidatedFile(
                root,
                "candidate.tmp",
                CleanupCategory.PotentialCandidate,
                true
            );

            var strategy = new FakeDeletionStrategy();

            var service = new CleanupExecutionService(
                strategy,
                new RecordingCleanupAuditLog()
            );

            var plan = new CleanupPlan(new[] { candidate });

            CleanupExecutionReport report = await service.ExecuteAsync(
                plan,
                userConfirmed: false
            );

            Assert.Equal(0, strategy.Calls);
            Assert.Equal(1, report.NotConfirmedCount);
            Assert.True(File.Exists(candidate.ClassifiedFile.File.FullPath));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Confirmed_DeletesOnlyEligibleTestFile()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            ValidatedFile candidate = CreateValidatedFile(
                root,
                "candidate.tmp",
                CleanupCategory.PotentialCandidate,
                true
            );

            ValidatedFile protectedFile = CreateValidatedFile(
                root,
                "program.exe",
                CleanupCategory.Protected,
                false
            );

            var strategy = new FakeDeletionStrategy();

            var service = new CleanupExecutionService(
                strategy,
                new RecordingCleanupAuditLog()
            );

            var plan = new CleanupPlan(
                new[] { candidate, protectedFile }
            );

            CleanupExecutionReport report = await service.ExecuteAsync(
                plan,
                userConfirmed: true
            );

            Assert.Equal(1, strategy.Calls);
            Assert.Equal(1, report.DeletedCount);
            Assert.Equal(1, report.RejectedCount);

            Assert.False(File.Exists(candidate.ClassifiedFile.File.FullPath));

            Assert.True(File.Exists(protectedFile.ClassifiedFile.File.FullPath));

            Assert.True(report.DeletedBytes > 0);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_DeletionFailure_RecordsFailure()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            ValidatedFile candidate = CreateValidatedFile(
                root,
                "candidate.tmp",
                CleanupCategory.PotentialCandidate,
                true
            );

            var strategy = new FakeDeletionStrategy
            {
                ShouldFail = true
            };

            var service = new CleanupExecutionService(
                strategy,
                new RecordingCleanupAuditLog()
            );

            var plan = new CleanupPlan(new[] { candidate });

            CleanupExecutionReport report = await service.ExecuteAsync(
                plan,
                userConfirmed: true
            );

            Assert.Equal(1, report.FailedCount);
            Assert.Equal(0, report.DeletedCount);

            Assert.True(File.Exists(candidate.ClassifiedFile.File.FullPath));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_CancelledOperation_DoesNotDeleteFiles()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            ValidatedFile candidate = CreateValidatedFile(
                root,
                "candidate.tmp",
                CleanupCategory.PotentialCandidate,
                true
            );

            var strategy = new FakeDeletionStrategy();

            var service = new CleanupExecutionService(
                strategy,
                new RecordingCleanupAuditLog()
            );

            var plan = new CleanupPlan(new[] { candidate });

            using var cancellationSource = new CancellationTokenSource();

            cancellationSource.Cancel();

            CleanupExecutionReport report = await service.ExecuteAsync(
                plan,
                userConfirmed: true,
                cancellationSource.Token
            );

            Assert.Equal(0, strategy.Calls);
            Assert.Equal(1, report.CancelledCount);

            Assert.True(File.Exists(candidate.ClassifiedFile.File.FullPath));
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
            $"TempCleaner.Execution.{Guid.NewGuid():N}"
        );

        Directory.CreateDirectory(path);

        return path;
    }

    private static ValidatedFile CreateValidatedFile(
        string root,
        string fileName,
        CleanupCategory category,
        bool isEligible)
    {
        string path = Path.Combine(root, fileName);

        File.WriteAllText(path, "temporary test data");

        var info = new FileInfo(path);

        var scannedFile = new ScannedFile(
            info.FullName,
            info.Name,
            "Test",
            info.Length,
            info.LastWriteTimeUtc
        );

        var classifiedFile = new ClassifiedFile(
            scannedFile,
            category,
            "Test classification"
        );

        var validationResult = new CleanupValidationResult(
            isEligible,
            isEligible ? "Approved" : "Rejected"
        );

        return new ValidatedFile(
            classifiedFile,
            validationResult
        );
    }

    // Esta estrategia solo pertenece a las pruebas automatizadas.
    // Nunca debe utilizarse como estrategia de producción.
    private sealed class FakeDeletionStrategy : IFileDeletionStrategy
    {
        public int Calls { get; private set; }

        public bool ShouldFail { get; set; }

        public CleanupExecutionItemResult Delete(
            ValidatedFile file,
            CancellationToken cancellationToken = default)
        {
            Calls++;

            cancellationToken.ThrowIfCancellationRequested();

            if (ShouldFail)
            {
                throw new IOException("Error simulado de eliminación.");
            }

            string path = file.ClassifiedFile.File.FullPath;

            File.Delete(path);

            return new CleanupExecutionItemResult(
                file.ClassifiedFile.File.Name,
                path,
                file.ClassifiedFile.File.SizeBytes,
                CleanupExecutionStatus.Deleted,
                "Eliminación simulada correctamente en una carpeta de prueba."
            );
        }
    }
}
