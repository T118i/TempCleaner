namespace TempCleaner.Core.Models;

public sealed record ScannedFile(
    string FullPath,
    string Name,
    string LocationName,
    long SizeBytes,
    DateTime LastModifiedUtc,
    FileIdentity? Identity = null
);