
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using TempCleaner.Core.Models;
using TempCleaner.Core.Services;

namespace TempCleaner.App;

public sealed class DemoCleanupLocationProvider :
    ICleanupLocationProvider,
    IDisposable
{
    private readonly IReadOnlyList<ScanLocation> _locations;
    private bool _disposed;

    public string RootPath { get; }

    public DemoCleanupLocationProvider()
    {
        string temporaryDirectory = Path.GetTempPath();

        RootPath = Path.GetFullPath(
            Path.Combine(
                temporaryDirectory,
                $"TempCleaner-Demo-{Guid.NewGuid():N}"
            )
        );

        Directory.CreateDirectory(RootPath);

        try
        {
            FileAttributes attributes = File.GetAttributes(RootPath);

            if ((attributes & FileAttributes.Directory) == 0 ||
                (attributes & FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException(
                    "La carpeta de demostración no es una carpeta normal."
                );
            }

            CreateSampleFile(
                "old-cache.tmp",
                "Archivo temporal de demostración antiguo.",
                DateTime.UtcNow.AddDays(-12)
            );

            CreateSampleFile(
                "old-session.temp",
                "Archivo de sesión de demostración antiguo.",
                DateTime.UtcNow.AddDays(-15)
            );

            CreateSampleFile(
                "recent-temp.tmp",
                "Archivo reciente que requiere revisión.",
                DateTime.UtcNow.AddDays(-1)
            );

            CreateSampleFile(
                "protected-placeholder.exe",
                "Este archivo es solamente un texto de prueba. No es ejecutable.",
                DateTime.UtcNow.AddDays(-12)
            );

            _locations = Array.AsReadOnly(
                new[]
                {
                    new ScanLocation(
                        "Carpeta de demostración",
                        RootPath
                    )
                }
            );
        }
        catch
        {
            try
            {
                Directory.Delete(RootPath, recursive: true);
            }
            catch (IOException)
            {
                // La carpeta temporal puede requerir limpieza posterior.
            }
            catch (UnauthorizedAccessException)
            {
                // No ocultar el error original de inicialización.
            }

            throw;
        }
    }

    public IReadOnlyList<ScanLocation> GetAvailableLocations()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        return _locations;
    }

    private void CreateSampleFile(
        string fileName,
        string content,
        DateTime lastModifiedUtc)
    {
        string path = Path.Combine(RootPath, fileName);

        File.WriteAllText(path, content);

        File.SetLastWriteTimeUtc(
            path,
            lastModifiedUtc
        );
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        try
        {
            if (Directory.Exists(RootPath))
            {
                Directory.Delete(RootPath, recursive: true);
            }
        }
        catch (Exception ex) when (
            ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine(
                $"No se pudo limpiar la carpeta demo: {ex.Message}"
            );
        }
    }
}
