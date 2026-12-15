namespace TempCleaner.Core.Models;

public sealed class CleanupAnalysisReport
{
    public IReadOnlyList<ClassifiedFile> ClassifiedFiles { get; }

    public IReadOnlyList<ScannedFile> Files { get; }

    public IReadOnlyList<ScanIssue> Issues { get; }

    public int TotalFiles => Files.Count;

    public int IssueCount => Issues.Count;

    public long TotalSizeBytes =>
        Files.Sum(file => file.SizeBytes);

    public int PotentialCandidateCount =>
        ClassifiedFiles.Count(file =>
            file.Category == CleanupCategory.PotentialCandidate);

    public int ReviewRequiredCount =>
        ClassifiedFiles.Count(file =>
            file.Category == CleanupCategory.ReviewRequired);

    public int ProtectedCount =>
        ClassifiedFiles.Count(file =>
            file.Category == CleanupCategory.Protected);

    public long PotentialCandidateSizeBytes =>
        ClassifiedFiles
            .Where(file => file.Category == CleanupCategory.PotentialCandidate)
            .Sum(file => file.File.SizeBytes);

    public long ReviewRequiredSizeBytes =>
        ClassifiedFiles
            .Where(file => file.Category == CleanupCategory.ReviewRequired)
            .Sum(file => file.File.SizeBytes);

    public long ProtectedSizeBytes =>
        ClassifiedFiles
            .Where(file => file.Category == CleanupCategory.Protected)
            .Sum(file => file.File.SizeBytes);

    public CleanupAnalysisReport(
        IEnumerable<ClassifiedFile> classifiedFiles,
        IEnumerable<ScanIssue> issues)
    {
        ClassifiedFiles = classifiedFiles.ToArray();

        Files = ClassifiedFiles
            .Select(file => file.File)
            .ToArray();

        Issues = issues.ToArray();
    }
}