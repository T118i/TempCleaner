
using TempCleaner.Core.Models;
using TempCleaner.Core.Services;
using Xunit;

namespace TempCleaner.Tests;

public sealed class JsonLinesCleanupAuditReaderTests
{
    [Fact]
    public void ReadAll_WhenLogFileDoesNotExist_ReturnsEmptyCollection()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var reader = new JsonLinesCleanupAuditReader(root);

            IReadOnlyList<CleanupAuditRecord> records =
                reader.ReadAll();

            Assert.Empty(records);
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void ReadAll_WhenLogContainsMultipleEvents_ReturnsAllRecords()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var auditLog = new JsonLinesCleanupAuditLog(root);

            Guid operationId = Guid.NewGuid();

            string filePath = Path.Combine(
                root,
                "candidate.tmp"
            );

            DateTime timestamp = DateTime.UtcNow;

            var intentRecord = new CleanupAuditRecord(
                operationId,
                timestamp,
                CleanupAuditEventType.DeleteIntent,
                "candidate.tmp",
                filePath,
                1024,
                null,
                "Se registró la intención de eliminación."
            );

            var resultRecord = new CleanupAuditRecord(
                operationId,
                timestamp.AddSeconds(1),
                CleanupAuditEventType.DeleteResult,
                "candidate.tmp",
                filePath,
                1024,
                CleanupExecutionStatus.Deleted,
                "Archivo eliminado correctamente."
            );

            var itemRecord = new CleanupAuditRecord(
                operationId,
                timestamp.AddSeconds(2),
                CleanupAuditEventType.ItemResult,
                "protected.exe",
                Path.Combine(root, "protected.exe"),
                2048,
                CleanupExecutionStatus.Rejected,
                "Archivo protegido."
            );

            auditLog.Append(intentRecord);
            auditLog.Append(resultRecord);
            auditLog.Append(itemRecord);

            var reader = new JsonLinesCleanupAuditReader(root);

            IReadOnlyList<CleanupAuditRecord> records =
                reader.ReadAll();

            Assert.Equal(3, records.Count);

            Assert.Equal(
                CleanupAuditEventType.DeleteIntent,
                records[0].EventType
            );

            Assert.Equal(
                CleanupAuditEventType.DeleteResult,
                records[1].EventType
            );

            Assert.Equal(
                CleanupAuditEventType.ItemResult,
                records[2].EventType
            );

            Assert.Equal(
                operationId,
                records[0].OperationId
            );

            Assert.Equal(
                operationId,
                records[1].OperationId
            );

            Assert.Equal(
                operationId,
                records[2].OperationId
            );

            Assert.Equal(
                CleanupExecutionStatus.Deleted,
                records[1].Status
            );

            Assert.Equal(
                CleanupExecutionStatus.Rejected,
                records[2].Status
            );

            Assert.Equal(
                DateTimeKind.Utc,
                records[0].TimestampUtc.Kind
            );
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void ReadAll_WhenLogContainsBlankLines_SkipsThem()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var auditLog = new JsonLinesCleanupAuditLog(root);

            var record = new CleanupAuditRecord(
                Guid.NewGuid(),
                DateTime.UtcNow,
                CleanupAuditEventType.ItemResult,
                "candidate.tmp",
                Path.Combine(root, "candidate.tmp"),
                512,
                CleanupExecutionStatus.NotConfirmed,
                "Operación no confirmada."
            );

            auditLog.Append(record);

            // Agregar líneas vacías al archivo existente.
            File.AppendAllText(
                auditLog.LogFilePath,
                Environment.NewLine + Environment.NewLine
            );

            var reader = new JsonLinesCleanupAuditReader(root);

            IReadOnlyList<CleanupAuditRecord> records =
                reader.ReadAll();

            Assert.Single(records);

            Assert.Equal(
                record.OperationId,
                records[0].OperationId
            );
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public void ReadAll_WhenLogContainsInvalidJson_ThrowsInvalidDataException()
    {
        string root = CreateTemporaryDirectory();

        try
        {
            var reader = new JsonLinesCleanupAuditReader(root);

            string invalidContent =
                "{invalid json}" + Environment.NewLine;

            File.WriteAllText(
                reader.LogFilePath,
                invalidContent
            );

            InvalidDataException exception =
                Assert.Throws<InvalidDataException>(
                    () => reader.ReadAll()
                );

            Assert.Contains("línea 1", exception.Message);

            // El archivo original no debe modificarse.
            Assert.Equal(
                invalidContent,
                File.ReadAllText(reader.LogFilePath)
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
            $"TempCleaner.AuditReaderTests.{Guid.NewGuid():N}"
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
