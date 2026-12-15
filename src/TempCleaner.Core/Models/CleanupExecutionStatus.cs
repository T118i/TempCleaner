namespace TempCleaner.Core.Models;

public enum CleanupExecutionStatus
{
    Deleted,
    Rejected,
    Failed,
    NotConfirmed,
    Cancelled
}