using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

public sealed class CleanupLocationProvider : ICleanupLocationProvider
{
    public IReadOnlyList<ScanLocation> GetAvailableLocations()
    {
        if (!OperatingSystem.IsWindows())
        {
            return Array.Empty<ScanLocation>();
        }

        var locations = new List<ScanLocation>();

        var seenPaths = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase
        );

        string localAppData = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData
        );

        string windowsDirectory = Environment.GetFolderPath(
            Environment.SpecialFolder.Windows
        );

        AddLocation(
            locations,
            seenPaths,
            "Temporales del usuario",
            localAppData
        );

        AddLocation(
            locations,
            seenPaths,
            "Temporales de Windows",
            windowsDirectory
        );

        return locations.AsReadOnly();
    }

    private static void AddLocation(
        List<ScanLocation> locations,
        HashSet<string> seenPaths,
        string name,
        string baseDirectory)
    {
        if (string.IsNullOrWhiteSpace(baseDirectory))
        {
            return;
        }

        try
        {
            string path = Path.GetFullPath(
                Path.Combine(baseDirectory, "Temp")
            );

            if (!Directory.Exists(path))
            {
                return;
            }

            FileAttributes attributes = File.GetAttributes(path);

            if ((attributes & FileAttributes.Directory) == 0)
            {
                return;
            }

            // Evitar enlaces simbólicos y junctions.
            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                return;
            }

            // Evitar ubicaciones duplicadas.
            if (!seenPaths.Add(path))
            {
                return;
            }

            locations.Add(new ScanLocation(name, path));
        }
        catch (Exception ex) when (
            ex is UnauthorizedAccessException
            or IOException
            or ArgumentException
            or NotSupportedException
            or System.Security.SecurityException)
        {
            // Una ubicación inaccesible no debe detener el proceso.
        }
    }
}