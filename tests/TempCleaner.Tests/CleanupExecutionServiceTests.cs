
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
            var auditLog = new RecordingCleanupAuditLog();

            var service = new CleanupExecutionService(
                strategy,
                auditLog
            );

            var plan = new CleanupPlan(new[] { candidate });

            CleanupExecutionReport report = await service.ExecuteAsync(
                plan,
                userConfirmed: false
            );

            Assert.Equal(0, strategy.Calls);
            Assert.Equal(1, report.NotConfirmedCount);

            Assert.True(
                File.Exists(candidate.ClassifiedFile.File.FullPath)
            );

            // Comprobar registro de auditoría.
            Assert.Single(auditLog.Records);

            Assert.Equal(
                CleanupAuditEventType.ItemResult,
                auditLog.Records[0].EventType
            );

            Assert.Equal(
                CleanupExecutionStatus.NotConfirmed,
                auditLog.Records[0].Status
            );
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
            var auditLog = new RecordingCleanupAuditLog();

            var service = new CleanupExecutionService(
                strategy,
                auditLog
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

            Assert.False(
                File.Exists(candidate.ClassifiedFile.File.FullPath)
            );

            Assert.True(
                File.Exists(protectedFile.ClassifiedFile.File.FullPath)
            );

            Assert.True(report.DeletedBytes > 0);

            // Comprobar los tres eventos de auditoría.
            Assert.Equal(3, auditLog.Records.Count);

            Assert.Equal(
                CleanupAuditEventType.DeleteIntent,
                auditLog.Records[0].EventType
            );

            Assert.Equal(
                CleanupAuditEventType.DeleteResult,
                auditLog.Records[1].EventType
            );

            Assert.Equal(
                CleanupAuditEventType.ItemResult,
                auditLog.Records[2].EventType
            );

            Assert.Equal(
                CleanupExecutionStatus.Rejected,
                auditLog.Records[2].Status
            );

            // Los registros deben pertenecer a la misma operación.
            Assert.All(
                auditLog.Records,
                record => Assert.Equal(
                    auditLog.Records[0].OperationId,
                    record.OperationId
                )
            );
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

            var auditLog = new RecordingCleanupAuditLog();

            var service = new CleanupExecutionService(
                strategy,
                auditLog
            );

            var plan = new CleanupPlan(new[] { candidate });

            CleanupExecutionReport report = await service.ExecuteAsync(
                plan,
                userConfirmed: true
            );

            Assert.Equal(1, strategy.Calls);
            Assert.Equal(1, report.FailedCount);
            Assert.Equal(0, report.DeletedCount);

            // El archivo debe seguir existiendo.
            Assert.True(
                File.Exists(candidate.ClassifiedFile.File.FullPath)
            );

            // Deben existir dos eventos: intención y resultado fallido.
            Assert.Equal(2, auditLog.Records.Count);

            Assert.Equal(
                CleanupAuditEventType.DeleteIntent,
                auditLog.Records[0].EventType
            );

            Assert.Equal(
                CleanupAuditEventType.DeleteResult,
                auditLog.Records[1].EventType
            );

            Assert.Equal(
                CleanupExecutionStatus.Failed,
                auditLog.Records[1].Status
            );

            Assert.Equal(
                auditLog.Records[0].OperationId,
                auditLog.Records[1].OperationId
            );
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
            var auditLog = new RecordingCleanupAuditLog();

            var service = new CleanupExecutionService(
                strategy,
                auditLog
            );

            var plan = new CleanupPlan(new[] { candidate });

            using var cancellationSource =
                new CancellationTokenSource();

            cancellationSource.Cancel();

            CleanupExecutionReport report = await service.ExecuteAsync(
                plan,
                userConfirmed: true,
                cancellationSource.Token
            );

            Assert.Equal(0, strategy.Calls);
            Assert.Equal(1, report.CancelledCount);

            // El archivo original debe permanecer intacto.
            Assert.True(
                File.Exists(candidate.ClassifiedFile.File.FullPath)
            );

            // La cancelación debe quedar registrada.
            Assert.Single(auditLog.Records);

            Assert.Equal(
                CleanupAuditEventType.ItemResult,
                auditLog.Records[0].EventType
            );

            Assert.Equal(
                CleanupExecutionStatus.Cancelled,
                auditLog.Records[0].Status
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
                throw new IOException(
                    "Error simulado de eliminación."
                );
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
