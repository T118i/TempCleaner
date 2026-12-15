namespace TempCleaner.Core.Models;

public sealed record CleanupValidationResult(
    bool IsEligibleForConfirmation,
    string Reason
);