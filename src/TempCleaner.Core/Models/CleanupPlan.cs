
namespace TempCleaner.Core.Models;

public sealed class CleanupPlan
{
    public DateTime CreatedAtUtc { get; }

    public IReadOnlyList<ValidatedFile> Items { get; }

    public IReadOnlyList<ValidatedFile> EligibleItems { get; }

    public IReadOnlyList<ValidatedFile> RejectedItems { get; }

    public int SelectedCount => Items.Count;

    public int EligibleCount => EligibleItems.Count;

    public int RejectedCount => RejectedItems.Count;

    public long EstimatedBytes =>
        EligibleItems.Sum(item => item.ClassifiedFile.File.SizeBytes);

    // Este plan es exclusivamente una simulación.
    public bool IsDryRun => true;

    public CleanupPlan(IEnumerable<ValidatedFile> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        Items = items.ToArray();

        EligibleItems = Items
            .Where(item =>
                item.ValidationResult.IsEligibleForConfirmation)
            .ToArray();

        RejectedItems = Items
            .Where(item =>
                !item.ValidationResult.IsEligibleForConfirmation)
            .ToArray();

        CreatedAtUtc = DateTime.UtcNow;
    }
}
