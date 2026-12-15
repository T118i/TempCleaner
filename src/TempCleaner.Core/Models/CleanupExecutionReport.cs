namespace TempCleaner.Core.Models;

public sealed class CleanupExecutionReport
{
    public IReadOnlyList<CleanupExecutionItemResult> Items { get; }

    public int TotalCount => Items.Count;

    public int DeletedCount => Count(CleanupExecutionStatus.Deleted);

    public int RejectedCount => Count(CleanupExecutionStatus.Rejected);

    public int FailedCount => Count(CleanupExecutionStatus.Failed);

    public int NotConfirmedCount =>
        Count(CleanupExecutionStatus.NotConfirmed);

    public int CancelledCount =>
        Count(CleanupExecutionStatus.Cancelled);

    public long DeletedBytes =>
        Items
            .Where(item => item.Status == CleanupExecutionStatus.Deleted)
            .Sum(item => item.SizeBytes);

    public CleanupExecutionReport(
        IEnumerable<CleanupExecutionItemResult> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        Items = items.ToArray();
    }

    private int Count(CleanupExecutionStatus status)
    {
        return Items.Count(item => item.Status == status);
    }
}