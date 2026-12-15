using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

public sealed class CleanupClassifier
{
    private readonly TimeSpan _minimumAge;

    private static readonly HashSet<string> CandidateExtensions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ".tmp",
            ".temp"
        };

    private static readonly HashSet<string> ProtectedExtensions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ".exe",
            ".dll",
            ".sys",
            ".msi",
            ".bat",
            ".cmd",
            ".ps1",
            ".com",
            ".scr",
            ".lnk",
            ".db",
            ".sqlite",
            ".sqlite3",
            ".db-wal",
            ".db-shm"
        };

    public CleanupClassifier(TimeSpan? minimumAge = null)
    {
        _minimumAge = minimumAge ?? TimeSpan.FromDays(7);

        if (_minimumAge < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(minimumAge)
            );
        }
    }

    public IReadOnlyList<ClassifiedFile> Classify(
        IEnumerable<ScannedFile> files,
        IEnumerable<ScanLocation> approvedLocations,
        DateTime? nowUtc = null)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(approvedLocations);

        DateTime currentTime =
            (nowUtc ?? DateTime.UtcNow).ToUniversalTime();

        var roots = approvedLocations
            .Select(location => TryNormalizePath(location.RootPath))
            .Where(path => path is not null)
            .Select(path => path!)
            .ToArray();

        var results = new List<ClassifiedFile>();

        foreach (ScannedFile file in files)
        {
            results.Add(ClassifyFile(file, roots, currentTime));
        }

        return results.AsReadOnly();
    }

    private ClassifiedFile ClassifyFile(
        ScannedFile file,
        IReadOnlyList<string> approvedRoots,
        DateTime currentTime)
    {
        string? fullPath = TryNormalizePath(file.FullPath);

        if (fullPath is null ||
            !IsInsideApprovedLocation(fullPath, approvedRoots))
        {
            return new ClassifiedFile(
                file,
                CleanupCategory.Protected,
                "El archivo no pertenece a una ubicación autorizada."
            );
        }

        string extension = Path.GetExtension(fullPath);

        if (ProtectedExtensions.Contains(extension))
        {
            return new ClassifiedFile(
                file,
                CleanupCategory.Protected,
                "El tipo de archivo está protegido por la política de seguridad."
            );
        }

        DateTime modifiedUtc = file.LastModifiedUtc.ToUniversalTime();

        if (modifiedUtc > currentTime)
        {
            return new ClassifiedFile(
                file,
                CleanupCategory.ReviewRequired,
                "La fecha de modificación es posterior a la fecha actual."
            );
        }

        if (currentTime - modifiedUtc < _minimumAge)
        {
            return new ClassifiedFile(
                file,
                CleanupCategory.ReviewRequired,
                "El archivo es demasiado reciente."
            );
        }

        if (CandidateExtensions.Contains(extension))
        {
            return new ClassifiedFile(
                file,
                CleanupCategory.PotentialCandidate,
                "Archivo temporal antiguo en una ubicación autorizada. Requiere validaciones adicionales."
            );
        }

        return new ClassifiedFile(
            file,
            CleanupCategory.ReviewRequired,
            "La extensión no está incluida en la lista de candidatos."
        );
    }

    private static bool IsInsideApprovedLocation(
        string filePath,
        IReadOnlyList<string> roots)
    {
        foreach (string root in roots)
        {
            try
            {
                string relativePath = Path.GetRelativePath(
                    root,
                    filePath
                );

                if (relativePath == ".")
                    continue;

                if (Path.IsPathRooted(relativePath))
                    continue;

                if (relativePath == "..")
                    continue;

                if (relativePath.StartsWith(
                    ".." + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (Path.AltDirectorySeparatorChar !=
                    Path.DirectorySeparatorChar &&
                    relativePath.StartsWith(
                        ".." + Path.AltDirectorySeparatorChar,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                return true;
            }
            catch (Exception ex) when (
                ex is ArgumentException
                or IOException
                or NotSupportedException)
            {
                continue;
            }
        }

        return false;
    }

    private static string? TryNormalizePath(string path)
    {
        try
        {
            return Path.GetFullPath(path);
        }
        catch (Exception ex) when (
            ex is ArgumentException
            or IOException
            or NotSupportedException)
        {
            return null;
        }
    }
}