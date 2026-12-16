using System.Text.Json;
using TempCleaner.Core.Models;
using TempCleaner.Core.Services;
using Xunit;

namespace TempCleaner.Tests;

public sealed class JsonLinesCleanupAuditLogTests
{
    [Fact]
    public void Append_WritesIntentAndResultAsSeparateJsonLines()
    {
        string root = Path.Combine(
            Path.GetTempPath(),
            $"TempCleaner.AuditTests.{Guid.NewGuid():N}"
        );

        try
        {
            var auditLog = new JsonLinesCleanupAuditLog(root);

            Guid operationId = Guid.NewGuid();

            string filePath = Path.Combine(
                root,
                "candidate.tmp"
            );

            var intent = new CleanupAuditRecord(
                operationId,
                DateTime.UtcNow,
                CleanupAuditEventType.DeleteIntent,
                "candidate.tmp",
                filePath,
                1024,
                null,
                "Se autorizó iniciar la operación."
            );

            auditLog.Append(intent);

            var result = new CleanupAuditRecord(
                operationId,
                DateTime.UtcNow,
                CleanupAuditEventType.DeleteResult,
                "candidate.tmp",
                filePath,
                1024,
                CleanupExecutionStatus.Deleted,
                "Windows aceptó marcar el archivo para eliminación."
            );

            auditLog.Append(result);

            string[] lines = File.ReadAllLines(auditLog.LogFilePath);

            Assert.Equal(2, lines.Length);

            using JsonDocument intentDocument =
                JsonDocument.Parse(lines[0]);

            using JsonDocument resultDocument =
                JsonDocument.Parse(lines[1]);

            JsonElement intentRoot = intentDocument.RootElement;
            JsonElement resultRoot = resultDocument.RootElement;

            Assert.Equal(
                operationId.ToString(),
                intentRoot.GetProperty("operationId").GetString()
            );

            Assert.Equal(
                "DeleteIntent",
                intentRoot.GetProperty("eventType").GetString()
            );

            Assert.Equal(
                JsonValueKind.Null,
                intentRoot.GetProperty("status").ValueKind
            );

            Assert.Equal(
                "DeleteResult",
                resultRoot.GetProperty("eventType").GetString()
            );

            Assert.Equal(
                "Deleted",
                resultRoot.GetProperty("status").GetString()
            );

            Assert.Equal(
                filePath,
                resultRoot.GetProperty("fullPath").GetString()
            );
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }
}