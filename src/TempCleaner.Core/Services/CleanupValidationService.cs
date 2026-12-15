using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

public sealed class CleanupValidationService
{
    private readonly ICleanupLocationProvider _locationProvider;
    private readonly CleanupValidator _validator;

    public CleanupValidationService(
        ICleanupLocationProvider locationProvider,
        CleanupValidator validator)
    {
        _locationProvider = locationProvider
            ?? throw new ArgumentNullException(nameof(locationProvider));

        _validator = validator
            ?? throw new ArgumentNullException(nameof(validator));
    }

    public Task<IReadOnlyList<ValidatedFile>> ValidateAsync(
        IEnumerable<ClassifiedFile> files,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(files);

        ClassifiedFile[] fileSnapshot = files.ToArray();

        return Task.Run(
            () => Validate(fileSnapshot, cancellationToken),
            cancellationToken
        );
    }

    private IReadOnlyList<ValidatedFile> Validate(
        IEnumerable<ClassifiedFile> files,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ScanLocation> locations =
            _locationProvider.GetAvailableLocations();

        var results = new List<ValidatedFile>();

        foreach (ClassifiedFile file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();

            CleanupValidationResult validation =
                _validator.ValidateForConfirmation(
                    file,
                    locations
                );

            results.Add(new ValidatedFile(
                file,
                validation
            ));
        }

        return results.AsReadOnly();
    }
}