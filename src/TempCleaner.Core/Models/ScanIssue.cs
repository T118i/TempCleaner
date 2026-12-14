namespace TempCleaner.Core.Models;

public sealed record ScanIssue(
    string Path,
    string Message
);