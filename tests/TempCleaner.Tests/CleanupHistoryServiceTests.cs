
using TempCleaner.Core.Models;
using TempCleaner.Core.Services;
using Xunit;

namespace TempCleaner.Tests;

public sealed class CleanupHistoryServiceTests
{
    [Fact]
    public void GetHistory_WhenLogDoesNotExist_ReturnsEmptyCollection()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var reader = new JsonLinesCleanupAuditReader(root);
            var service = new CleanupHistoryService(reader);

            IReadOnlyList<CleanupHistoryEntry> history =
                service.GetHistory();

            Assert.Empty(history);
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void GetHistory_GroupsEventsAndCombinesIntentWithResult()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var auditLog = new JsonLinesCleanupAuditLog(root);

            Guid operationId = Guid.NewGuid();

            DateTime startedAt = new DateTime(
                2026, 12, 18, 10, 0, 0, DateTimeKind.Utc
            );

            string deletedPath = Path.Combine(
                root,
                "old-cache.tmp"
            );

            string rejectedPath = Path.Combine(
                root,
                "protected.exe"
            );

            auditLog.Append(new CleanupAuditRecord(
                operationId,
                startedAt,
                CleanupAuditEventType.DeleteIntent,
                "old-cache.tmp",
                deletedPath,
                1024,
                null,
                "Intención de eliminación."
            ));

            auditLog.Append(new CleanupAuditRecord(
                operationId,
                startedAt.AddSeconds(1),
                CleanupAuditEventType.DeleteResult,
                "old-cache.tmp",
                deletedPath,
                1024,
                CleanupExecutionStatus.Deleted,
                "Archivo eliminado."
            ));

            auditLog.Append(new CleanupAuditRecord(
                operationId,
                startedAt.AddSeconds(2),
                CleanupAuditEventType.ItemResult,
                "protected.exe",
                rejectedPath,
                2048,
                CleanupExecutionStatus.Rejected,
                "Archivo protegido."
            ));

            var reader = new JsonLinesCleanupAuditReader(root);
            var service = new CleanupHistoryService(reader);

            IReadOnlyList<CleanupHistoryEntry> history =
                service.GetHistory();

            CleanupHistoryEntry entry = Assert.Single(history);

            Assert.Equal(operationId, entry.OperationId);

            Assert.Equal(startedAt, entry.StartedAtUtc);

            Assert.Equal(
                startedAt.AddSeconds(2),
                entry.LastEventAtUtc
            );

            // La intención y el resultado representan un solo archivo.
            Assert.Equal(2, entry.TotalFileCount);

            Assert.Equal(1, entry.DeletedCount);
            Assert.Equal(1, entry.RejectedCount);

            Assert.Equal(0, entry.FailedCount);
            Assert.Equal(0, entry.IncompleteCount);

            Assert.Equal(1024, entry.DeletedBytes);

            Assert.True(entry.HasWarnings);

            Assert.Equal(2, entry.Items.Count);

            Assert.Equal(
                CleanupExecutionStatus.Deleted,
                entry.Items[0].Status
            );

            Assert.Equal(
                CleanupExecutionStatus.Rejected,
                entry.Items[1].Status
            );
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void GetHistory_WhenIntentHasNoResult_MarksItemAsIncomplete()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var auditLog = new JsonLinesCleanupAuditLog(root);

            Guid operationId = Guid.NewGuid();

            string filePath = Path.Combine(
                root,
                "interrupted.tmp"
            );

            auditLog.Append(new CleanupAuditRecord(
                operationId,
                DateTime.UtcNow,
                CleanupAuditEventType.DeleteIntent,
                "interrupted.tmp",
                filePath,
                4096,
                null,
                "Se registró la intención."
            ));

            var reader = new JsonLinesCleanupAuditReader(root);
            var service = new CleanupHistoryService(reader);

            CleanupHistoryEntry entry =
                Assert.Single(service.GetHistory());

            Assert.Equal(1, entry.TotalFileCount);

            Assert.Equal(1, entry.IncompleteCount);

            Assert.Equal(0, entry.DeletedCount);

            Assert.Equal(0, entry.DeletedBytes);

            Assert.True(entry.HasWarnings);

            Assert.True(entry.Items[0].IsIncomplete);

            Assert.Null(entry.Items[0].Status);
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void GetHistory_OrdersOperationsFromNewestToOldest()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var auditLog = new JsonLinesCleanupAuditLog(root);

            Guid olderOperationId = Guid.NewGuid();
            Guid newerOperationId = Guid.NewGuid();

            DateTime olderTimestamp = new DateTime(
                2026, 12, 17, 10, 0, 0, DateTimeKind.Utc
            );

            DateTime newerTimestamp = new DateTime(
                2026, 12, 18, 10, 0, 0, DateTimeKind.Utc
            );

            // Registrar primero la operación antigua.
            auditLog.Append(new CleanupAuditRecord(
                olderOperationId,
                olderTimestamp,
                CleanupAuditEventType.ItemResult,
                "old.tmp",
                Path.Combine(root, "old.tmp"),
                100,
                CleanupExecutionStatus.NotConfirmed,
                "Operación antigua."
            ));

            // Registrar después la operación nueva.
            auditLog.Append(new CleanupAuditRecord(
                newerOperationId,
                newerTimestamp,
                CleanupAuditEventType.ItemResult,
                "new.tmp",
                Path.Combine(root, "new.tmp"),
                200,
                CleanupExecutionStatus.NotConfirmed,
                "Operación nueva."
            ));

            var reader = new JsonLinesCleanupAuditReader(root);
            var service = new CleanupHistoryService(reader);

            IReadOnlyList<CleanupHistoryEntry> history =
                service.GetHistory();

            Assert.Equal(2, history.Count);

            Assert.Equal(
                newerOperationId,
                history[0].OperationId
            );

            Assert.Equal(
                olderOperationId,
                history[1].OperationId
            );
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void GetHistory_WhenResultHasNoIntent_PreservesHistoricalResult()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var auditLog = new JsonLinesCleanupAuditLog(root);

            Guid operationId = Guid.NewGuid();

            string filePath = Path.Combine(
                root,
                "legacy.tmp"
            );

            auditLog.Append(new CleanupAuditRecord(
                operationId,
                DateTime.UtcNow,
                CleanupAuditEventType.DeleteResult,
                "legacy.tmp",
                filePath,
                512,
                CleanupExecutionStatus.Deleted,
                "Resultado histórico."
            ));

            var reader = new JsonLinesCleanupAuditReader(root);
            var service = new CleanupHistoryService(reader);

            CleanupHistoryEntry entry =
                Assert.Single(service.GetHistory());

            Assert.Equal(1, entry.TotalFileCount);

            Assert.Equal(1, entry.DeletedCount);

            Assert.Equal(512, entry.DeletedBytes);

            Assert.Equal(
                CleanupExecutionStatus.Deleted,
                entry.Items[0].Status
            );
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    private static string CreateTemporaryDirectory()
    {
        string path = Path.Combine(
            Path.GetTempPath(),
            $"TempCleaner.HistoryTests.{Guid.NewGuid():N}"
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
}
