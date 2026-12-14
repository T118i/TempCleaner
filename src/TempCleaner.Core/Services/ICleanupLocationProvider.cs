using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

public interface ICleanupLocationProvider
{
    IReadOnlyList<ScanLocation> GetAvailableLocations();
}