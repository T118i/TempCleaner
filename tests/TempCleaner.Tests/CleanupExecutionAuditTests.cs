
using TempCleaner.Core.Models;
using TempCleaner.Core.Services;
using Xunit;

namespace TempCleaner.Tests;

public sealed class CleanupExecutionAuditTests
{
    [Fact]
    public async Task ExecuteAsync_Confirmed_LogsIntentBeforeResult()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            ValidatedFile candidate = CreateCandidate(root);

            var auditLog = new RecordingCleanupAuditLog();

            var strategy = new TestDeletionStrategy(
                auditLog,
                candidate.ClassifiedFile.File.FullPath
            );

            var service = new CleanupExecutionService(
                strategy,
                auditLog
            );

            var plan = new CleanupPlan(new[] { candidate });

            CleanupExecutionReport report = await service.ExecuteAsync(
                plan,
                userConfirmed: true
            );

            Assert.Equal(1, report.DeletedCount);
            Assert.True(strategy.SawIntentBeforeDelete);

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
                auditLog.Records[0].OperationId,
                auditLog.Records[1].OperationId
            );
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public async Task ExecuteAsync_WhenIntentLoggingFails_DoesNotDeleteFile()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            ValidatedFile candidate = CreateCandidate(root);

            string path = candidate.ClassifiedFile.File.FullPath;

            var auditLog = new RecordingCleanupAuditLog
            {
                FailOnAppendNumber = 1
            };

            var strategy = new TestDeletionStrategy(auditLog, path);

            var service = new CleanupExecutionService(
                strategy,
                auditLog
            );

            var plan = new CleanupPlan(new[] { candidate });

            CleanupExecutionReport report = await service.ExecuteAsync(
                plan,
                userConfirmed: true
            );

            Assert.Equal(0, strategy.Calls);
            Assert.Equal(1, report.FailedCount);

            Assert.True(File.Exists(path));

            Assert.Single(auditLog.Records);

            Assert.Equal(
                CleanupAuditEventType.ItemResult,
                auditLog.Records[0].EventType
            );

            Assert.Equal(
                CleanupExecutionStatus.Failed,
                auditLog.Records[0].Status
            );

            Assert.Contains(
                "No se intentó eliminar",
                report.Items[0].Message
            );
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public async Task ExecuteAsync_WhenResultLoggingFails_ReportsDeletionAndWarning()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            ValidatedFile candidate = CreateCandidate(root);

            string path = candidate.ClassifiedFile.File.FullPath;

            var auditLog = new RecordingCleanupAuditLog
            {
                FailOnAppendNumber = 2
            };

            var strategy = new TestDeletionStrategy(auditLog, path);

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
            Assert.Equal(1, report.DeletedCount);

            Assert.False(File.Exists(path));

            Assert.Single(auditLog.Records);

            Assert.Contains(
                "auditoría",
                report.Items[0].Message,
                StringComparison.OrdinalIgnoreCase
            );
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    private static ValidatedFile CreateCandidate(string root)
    {
        string path = Path.Combine(root, "candidate.tmp");

        File.WriteAllText(path, "Audit test data");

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
            CleanupCategory.PotentialCandidate,
            "Audit test"
        );

        return new ValidatedFile(
            classifiedFile,
            new CleanupValidationResult(true, "Approved")
        );
    }

    private static string CreateTemporaryDirectory()
    {
        string path = Path.Combine(
            Path.GetTempPath(),
            $"TempCleaner.AuditExecutionTests.{Guid.NewGuid():N}"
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

    private sealed class TestDeletionStrategy : IFileDeletionStrategy
    {
        private readonly RecordingCleanupAuditLog _auditLog;
        private readonly string _path;

        public int Calls { get; private set; }

        public bool SawIntentBeforeDelete { get; private set; }

        public TestDeletionStrategy(
            RecordingCleanupAuditLog auditLog,
            string path)
        {
            _auditLog = auditLog;
            _path = path;
        }

        public CleanupExecutionItemResult Delete(
            ValidatedFile file,
            CancellationToken cancellationToken = default)
        {
            Calls++;

            cancellationToken.ThrowIfCancellationRequested();

            SawIntentBeforeDelete =
                _auditLog.Records.Count > 0 &&
                _auditLog.Records[^1].EventType ==
                CleanupAuditEventType.DeleteIntent;

            File.Delete(_path);

            return new CleanupExecutionItemResult(
                Path.GetFileName(_path),
                _path,
                file.ClassifiedFile.File.SizeBytes,
                CleanupExecutionStatus.Deleted,
                "Archivo de prueba eliminado."
            );
        }
    }
}
