
using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

public sealed class CleanupValidator
{
    private readonly TimeSpan _minimumAge;

    private static readonly HashSet<string> AllowedExtensions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ".tmp",
            ".temp"
        };

    public CleanupValidator(TimeSpan? minimumAge = null)
    {
        _minimumAge = minimumAge ?? TimeSpan.FromDays(7);

        if (_minimumAge < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumAge));
        }
    }

    public CleanupValidationResult ValidateForConfirmation(
        ClassifiedFile classifiedFile,
        IEnumerable<ScanLocation> approvedLocations,
        DateTime? nowUtc = null)
    {
        ArgumentNullException.ThrowIfNull(classifiedFile);
        ArgumentNullException.ThrowIfNull(approvedLocations);

        if (classifiedFile.Category != CleanupCategory.PotentialCandidate)
        {
            return Reject("El archivo no está clasificado como candidato potencial.");
        }

        string? fullPath = TryNormalizePath(classifiedFile.File.FullPath);

        if (fullPath is null)
        {
            return Reject("La ruta del archivo no es válida.");
        }

        var roots = approvedLocations
            .Select(location => TryNormalizePath(location.RootPath))
            .Where(path => path is not null)
            .Select(path => path!)
            .ToArray();

        string? approvedRoot = roots.FirstOrDefault(
            root => IsStrictlyInside(fullPath, root)
        );

        if (approvedRoot is null)
        {
            return Reject("El archivo está fuera de las ubicaciones autorizadas.");
        }

        try
        {
            if (!Directory.Exists(approvedRoot))
            {
                return Reject("La ubicación autorizada ya no existe.");
            }

            FileAttributes rootAttributes =
                File.GetAttributes(approvedRoot);

            if ((rootAttributes & FileAttributes.ReparsePoint) != 0)
            {
                return Reject("La ubicación raíz es un enlace y no se puede validar.");
            }

            string relativePath = Path.GetRelativePath(
                approvedRoot,
                fullPath
            );

            string[] segments = relativePath.Split(
                new[]
                {
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar
                },
                StringSplitOptions.RemoveEmptyEntries
            );

            if (segments.Length == 0)
            {
                return Reject("La ruta no representa un archivo dentro de la ubicación.");
            }

            string currentPath = approvedRoot;

            // Verificar cada componente para evitar enlaces simbólicos.
            for (int index = 0; index < segments.Length; index++)
            {
                currentPath = Path.Combine(
                    currentPath,
                    segments[index]
                );

                FileAttributes attributes =
                    File.GetAttributes(currentPath);

                if ((attributes & FileAttributes.ReparsePoint) != 0)
                {
                    return Reject("Se detectó un enlace simbólico o junction.");
                }

                bool isDirectory =
                    (attributes & FileAttributes.Directory) != 0;

                bool isLastSegment =
                    index == segments.Length - 1;

                if (isLastSegment && isDirectory)
                {
                    return Reject("La ruta apunta a una carpeta, no a un archivo.");
                }

                if (!isLastSegment && !isDirectory)
                {
                    return Reject("La estructura de la ruta cambió.");
                }
            }

            var fileInfo = new FileInfo(fullPath);

            fileInfo.Refresh();

            if (!fileInfo.Exists)
            {
                return Reject("El archivo ya no existe.");
            }

            if (fileInfo.Length != classifiedFile.File.SizeBytes)
            {
                return Reject("El tamaño del archivo cambió desde el análisis.");
            }

            DateTime expectedModified =
                classifiedFile.File.LastModifiedUtc.ToUniversalTime();

            if (fileInfo.LastWriteTimeUtc != expectedModified)
            {
                return Reject("La fecha de modificación cambió desde el análisis.");
            }

            if (!AllowedExtensions.Contains(fileInfo.Extension))
            {
                return Reject("La extensión no está permitida para esta operación.");
            }

            DateTime currentTime =
                (nowUtc ?? DateTime.UtcNow).ToUniversalTime();

            if (fileInfo.LastWriteTimeUtc > currentTime)
            {
                return Reject("La fecha de modificación es posterior a la fecha actual.");
            }

            if (currentTime - fileInfo.LastWriteTimeUtc < _minimumAge)
            {
                return Reject("El archivo todavía no cumple la antigüedad mínima.");
            }

            // Comprobar acceso exclusivo. No modifica el archivo.
            // Es una comprobación conservadora de posibles bloqueos.
            using (var stream = new FileStream(
                fullPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.None))
            {
                // La apertura y el cierre son suficientes para esta comprobación.
            }

            return new CleanupValidationResult(
                true,
                "Superó las validaciones previas. Todavía requiere selección y confirmación explícita."
            );
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            return Reject(
                $"No se pudo validar el archivo: {ex.Message}"
            );
        }
    }

    private static bool IsStrictlyInside(
        string filePath,
        string rootPath)
    {
        try
        {
            string relativePath = Path.GetRelativePath(
                rootPath,
                filePath
            );

            if (relativePath == "." ||
                Path.IsPathRooted(relativePath))
            {
                return false;
            }

            if (relativePath == ".." ||
                relativePath.StartsWith(
                    ".." + Path.DirectorySeparatorChar,
                    StringComparison.Ordinal) ||
                relativePath.StartsWith(
                    ".." + Path.AltDirectorySeparatorChar,
                    StringComparison.Ordinal))
            {
                return false;
            }

            return true;
        }
        catch (Exception ex) when (
            ex is ArgumentException
            or IOException
            or NotSupportedException)
        {
            return false;
        }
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

    private static CleanupValidationResult Reject(string reason)
    {
        return new CleanupValidationResult(false, reason);
    }

    private static bool IsRecoverable(Exception exception)
    {
        return exception is
            UnauthorizedAccessException
            or IOException
            or ArgumentException
            or NotSupportedException
            or System.Security.SecurityException;
    }
}
