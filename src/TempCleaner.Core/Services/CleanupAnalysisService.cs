using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

public sealed class CleanupAnalysisService
{
    private readonly ICleanupLocationProvider _locationProvider;
    private readonly TempScanner _scanner;

    public CleanupAnalysisService(
        ICleanupLocationProvider locationProvider,
        TempScanner scanner)
    {
        _locationProvider = locationProvider
            ?? throw new ArgumentNullException(nameof(locationProvider));

        _scanner = scanner
            ?? throw new ArgumentNullException(nameof(scanner));
    }

    public Task<ScanResult> AnalyzeAsync(
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ScanLocation> locations =
            _locationProvider.GetAvailableLocations();

        return _scanner.ScanAsync(
            locations,
            cancellationToken
        );
    }
}