namespace TempCleaner.Core.Models;

public sealed record CleanupAuditRecord(
    Guid OperationId,
    DateTime TimestampUtc,
    CleanupAuditEventType EventType,
    string FileName,
    string FullPath,
    long SizeBytes,
    CleanupExecutionStatus? Status,
    string Message
);