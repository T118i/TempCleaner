
namespace TempCleaner.Core.Models;

public sealed record CleanupHistoryItem(
    string FileName,
    string FullPath,
    long SizeBytes,
    CleanupExecutionStatus? Status,
    string Message,
    DateTime TimestampUtc
)
{
    // Cuando no existe un resultado de eliminación,
    // el estado queda sin determinar.
    public bool IsIncomplete => Status is null;
}
