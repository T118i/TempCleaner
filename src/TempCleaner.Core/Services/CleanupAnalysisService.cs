using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

public sealed class CleanupAnalysisService
{
    private readonly ICleanupLocationProvider _locationProvider;
    private readonly TempScanner _scanner;
    private readonly CleanupClassifier _classifier;

    public CleanupAnalysisService(
        ICleanupLocationProvider locationProvider,
        TempScanner scanner,
        CleanupClassifier classifier)
    {
        _locationProvider = locationProvider
            ?? throw new ArgumentNullException(nameof(locationProvider));

        _scanner = scanner
            ?? throw new ArgumentNullException(nameof(scanner));

        _classifier = classifier
            ?? throw new ArgumentNullException(nameof(classifier));
    }

    public async Task<CleanupAnalysisReport> AnalyzeAsync(
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ScanLocation> locations =
            _locationProvider.GetAvailableLocations();

        ScanResult scanResult = await _scanner.ScanAsync(
            locations,
            cancellationToken
        );

        IReadOnlyList<ClassifiedFile> classifiedFiles =
            _classifier.Classify(
                scanResult.Files,
                locations
            );

        return new CleanupAnalysisReport(
            classifiedFiles,
            scanResult.Issues
        );
    }
}