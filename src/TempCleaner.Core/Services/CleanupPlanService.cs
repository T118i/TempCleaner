
using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

public sealed class CleanupPlanService
{
    private readonly CleanupValidationService _validationService;

    public CleanupPlanService(
        CleanupValidationService validationService)
    {
        _validationService = validationService
            ?? throw new ArgumentNullException(
                nameof(validationService));
    }

    public async Task<CleanupPlan> CreateDryRunAsync(
        IEnumerable<ClassifiedFile> selectedFiles,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(selectedFiles);

        ClassifiedFile[] fileSnapshot = selectedFiles.ToArray();

        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<ValidatedFile> validatedFiles =
            await _validationService.ValidateAsync(
                fileSnapshot,
                cancellationToken
            );

        cancellationToken.ThrowIfCancellationRequested();

        return new CleanupPlan(validatedFiles);
    }
}
