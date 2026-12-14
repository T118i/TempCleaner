using TempCleaner.Core.Services;
using Xunit;

namespace TempCleaner.Tests;

public sealed class CleanupLocationProviderTests
{
    [Fact]
    public void GetAvailableLocations_ReturnsOnlyApprovedDirectories()
    {
        var provider = new CleanupLocationProvider();

        var locations = provider.GetAvailableLocations();

        var approvedPaths = new List<string>();

        string localAppData = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData
        );

        string windowsDirectory = Environment.GetFolderPath(
            Environment.SpecialFolder.Windows
        );

        if (!string.IsNullOrWhiteSpace(localAppData))
        {
            approvedPaths.Add(
                Path.GetFullPath(Path.Combine(localAppData, "Temp"))
            );
        }

        if (!string.IsNullOrWhiteSpace(windowsDirectory))
        {
            approvedPaths.Add(
                Path.GetFullPath(Path.Combine(windowsDirectory, "Temp"))
            );
        }

        foreach (var location in locations)
        {
            string actualPath = Path.GetFullPath(location.RootPath);

            Assert.Contains(
                actualPath,
                approvedPaths,
                StringComparer.OrdinalIgnoreCase
            );

            Assert.True(Directory.Exists(actualPath));
        }

        int uniquePaths = locations
            .Select(location => location.RootPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();

        Assert.Equal(locations.Count, uniquePaths);
    }
}