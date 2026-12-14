namespace TempCleaner.Core.Models;

public sealed class ScanResult
{
    public IReadOnlyList<ScannedFile> Files { get; }

    public IReadOnlyList<ScanIssue> Issues { get; }

    public int TotalFiles => Files.Count;

    public int IssueCount => Issues.Count;

    public long TotalSizeBytes =>
        Files.Sum(file => file.SizeBytes);

    public ScanResult(
        IEnumerable<ScannedFile> files,
        IEnumerable<ScanIssue> issues)
    {
        Files = files.ToArray();
        Issues = issues.ToArray();
    }
}