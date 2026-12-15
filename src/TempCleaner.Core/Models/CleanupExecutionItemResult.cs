namespace TempCleaner.Core.Models;

public sealed record CleanupExecutionItemResult(
    string FileName,
    string FullPath,
    long SizeBytes,
    CleanupExecutionStatus Status,
    string Message
);