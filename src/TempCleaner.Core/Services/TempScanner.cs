using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

public sealed class TempScanner
{
    public Task<ScanResult> ScanAsync(
        IEnumerable<ScanLocation> locations,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(locations);

        ScanLocation[] locationSnapshot = locations.ToArray();

        return Task.Run(
            () => Scan(locationSnapshot, cancellationToken),
            cancellationToken
        );
    }

    private static ScanResult Scan(
        IEnumerable<ScanLocation> locations,
        CancellationToken cancellationToken)
    {
        var files = new List<ScannedFile>();
        var issues = new List<ScanIssue>();

        var seenFiles = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase
        );

        foreach (ScanLocation location in locations)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(location.Name) ||
                string.IsNullOrWhiteSpace(location.RootPath))
            {
                issues.Add(new ScanIssue(
                    string.Empty,
                    "La ubicación no tiene un nombre o una ruta válida."
                ));

                continue;
            }

            string rootPath;

            try
            {
                rootPath = Path.GetFullPath(location.RootPath);
            }
            catch (Exception ex) when (IsRecoverable(ex))
            {
                issues.Add(new ScanIssue(location.RootPath, ex.Message));
                continue;
            }

            if (!Directory.Exists(rootPath))
            {
                issues.Add(new ScanIssue(
                    rootPath,
                    "La carpeta no existe o no está accesible."
                ));

                continue;
            }

            try
            {
                FileAttributes rootAttributes =
                    File.GetAttributes(rootPath);

                if ((rootAttributes & FileAttributes.ReparsePoint) != 0)
                {
                    issues.Add(new ScanIssue(
                        rootPath,
                        "La carpeta raíz es un enlace y se omitió por seguridad."
                    ));

                    continue;
                }
            }
            catch (Exception ex) when (IsRecoverable(ex))
            {
                issues.Add(new ScanIssue(rootPath, ex.Message));
                continue;
            }

            var pendingDirectories = new Stack<string>();

            pendingDirectories.Push(rootPath);

            while (pendingDirectories.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();

                string currentDirectory = pendingDirectories.Pop();

                try
                {
                    foreach (string entryPath in
                             Directory.EnumerateFileSystemEntries(currentDirectory))
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        try
                        {
                            FileAttributes attributes =
                                File.GetAttributes(entryPath);

                            // No seguir enlaces simbólicos ni junctions.
                            if ((attributes & FileAttributes.ReparsePoint) != 0)
                            {
                                continue;
                            }

                            // Guardar las subcarpetas para analizarlas.
                            if ((attributes & FileAttributes.Directory) != 0)
                            {
                                pendingDirectories.Push(entryPath);
                                continue;
                            }

                            var fileInfo = new FileInfo(entryPath);

                            fileInfo.Refresh();

                            // El archivo pudo desaparecer durante el análisis.
                            if (!fileInfo.Exists)
                            {
                                continue;
                            }

                            string fullPath = fileInfo.FullName;

                            // Evitar contabilizar dos veces el mismo archivo.
                            if (!seenFiles.Add(fullPath))
                            {
                                continue;
                            }

                            long sizeBytes = fileInfo.Length;

                            DateTime lastModifiedUtc = fileInfo.LastWriteTimeUtc;

                            FileIdentity? identity = null;

                            // Windows: obtener los metadatos desde el mismo identificador.
                            if (OperatingSystem.IsWindows())
                            {
                                WindowsFileSnapshot? snapshot =
                                    WindowsFileIdentityReader.TryRead(fullPath);

                                if (snapshot is null)
                                {
                                    issues.Add(new ScanIssue(
                                        fullPath,
                                        "No se pudo capturar la identidad del archivo. Se omitió por seguridad."
                                    ));

                                    continue;
                                }

                                sizeBytes = snapshot.SizeBytes;
                                lastModifiedUtc = snapshot.LastWriteTimeUtc;
                                identity = snapshot.Identity;
                            }

                            files.Add(new ScannedFile(
                                fullPath,
                                fileInfo.Name,
                                location.Name,
                                sizeBytes,
                                lastModifiedUtc,
                                identity
                            ));
                        }
                        catch (Exception ex) when (IsRecoverable(ex))
                        {
                            issues.Add(new ScanIssue(entryPath, ex.Message));
                        }
                    }
                }
                catch (Exception ex) when (IsRecoverable(ex))
                {
                    issues.Add(new ScanIssue(currentDirectory, ex.Message));
                }
            }
        }

        return new ScanResult(files, issues);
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