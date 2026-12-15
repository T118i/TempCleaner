namespace TempCleaner.Core.Models;

public sealed record ClassifiedFile(
    ScannedFile File,
    CleanupCategory Category,
    string Reason
);