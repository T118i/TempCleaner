namespace TempCleaner.Core.Models;

public sealed record ValidatedFile(
    ClassifiedFile ClassifiedFile,
    CleanupValidationResult ValidationResult
);