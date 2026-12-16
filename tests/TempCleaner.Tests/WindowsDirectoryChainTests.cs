
using System.Diagnostics;
using TempCleaner.Core.Models;
using TempCleaner.Core.Services;
using Xunit;

namespace TempCleaner.Tests;

public sealed class WindowsDirectoryChainTests
{
    [Fact]
    public async Task Delete_WhenApprovedRootBecomesJunction_RejectsOperation()
    {
        if (!OperatingSystem.IsWindows())
            return;

        string parent = CreateTemporaryDirectory();

        string approvedRoot = Path.Combine(parent, "Approved");
        string movedRoot = Path.Combine(parent, "Moved");

        bool junctionCreated = false;

        Directory.CreateDirectory(approvedRoot);

        try
        {
            string filePath = Path.Combine(approvedRoot, "candidate.tmp");

            File.WriteAllText(filePath, "Junction protection test");
            File.SetLastWriteTimeUtc(
                filePath,
                DateTime.UtcNow.AddDays(-10)
            );

            // Capturar la identidad antes de modificar la carpeta.
            var scanner = new TempScanner();

            ScanResult scanResult = await scanner.ScanAsync(
                new[]
                {
                    new ScanLocation("Test", approvedRoot)
                }
            );

            ScannedFile scannedFile = Assert.Single(
                scanResult.Files,
                file => file.Name == "candidate.tmp"
            );

            Assert.NotNull(scannedFile.Identity);

            var candidate = new ValidatedFile(
                new ClassifiedFile(
                    scannedFile,
                    CleanupCategory.PotentialCandidate,
                    "Junction test"
                ),
                new CleanupValidationResult(
                    true,
                    "Test validation passed"
                )
            );

            // Mover la carpeta original conservando el archivo.
            Directory.Move(approvedRoot, movedRoot);

            // Crear una junction en la ubicación autorizada original.
            CreateJunction(approvedRoot, movedRoot);
            junctionCreated = true;

            var strategy = new WindowsFileDeletionStrategy(
                new FixedLocationProvider(approvedRoot)
            );

            CleanupExecutionItemResult result = strategy.Delete(candidate);

            Assert.Equal(CleanupExecutionStatus.Rejected, result.Status);

            Assert.Contains(
                "enlace",
                result.Message,
                StringComparison.OrdinalIgnoreCase
            );

            // El archivo original debe seguir existiendo.
            Assert.True(File.Exists(filePath));

            Assert.True(File.Exists(
                Path.Combine(movedRoot, "candidate.tmp")
            ));
        }
        finally
        {
            // Eliminar primero la junction, nunca su destino.
            if (junctionCreated && Directory.Exists(approvedRoot))
            {
                Directory.Delete(approvedRoot, recursive: false);
            }

            if (Directory.Exists(movedRoot))
            {
                Directory.Delete(movedRoot, recursive: true);
            }

            if (Directory.Exists(approvedRoot))
            {
                Directory.Delete(approvedRoot, recursive: true);
            }

            if (Directory.Exists(parent))
            {
                Directory.Delete(parent, recursive: true);
            }
        }
    }

    [Fact]
    public async Task Delete_WhenNestedDirectoryBecomesJunction_RejectsOperation()
    {
        if (!OperatingSystem.IsWindows())
            return;

        string parent = CreateTemporaryDirectory();

        string approvedRoot = Path.Combine(parent, "Approved");
        string nested = Path.Combine(approvedRoot, "Nested");
        string movedNested = Path.Combine(parent, "MovedNested");

        bool junctionCreated = false;

        Directory.CreateDirectory(nested);

        try
        {
            string filePath = Path.Combine(nested, "candidate.tmp");

            File.WriteAllText(filePath, "Nested junction test");
            File.SetLastWriteTimeUtc(
                filePath,
                DateTime.UtcNow.AddDays(-10)
            );

            // Capturar la identidad antes de modificar la subcarpeta.
            var scanner = new TempScanner();

            ScanResult scanResult = await scanner.ScanAsync(
                new[]
                {
                    new ScanLocation("Test", approvedRoot)
                }
            );

            ScannedFile scannedFile = Assert.Single(
                scanResult.Files,
                file => file.Name == "candidate.tmp"
            );

            Assert.NotNull(scannedFile.Identity);

            var candidate = new ValidatedFile(
                new ClassifiedFile(
                    scannedFile,
                    CleanupCategory.PotentialCandidate,
                    "Nested junction test"
                ),
                new CleanupValidationResult(
                    true,
                    "Test validation passed"
                )
            );

            // Mover la subcarpeta original conservando el archivo.
            Directory.Move(nested, movedNested);

            // Reemplazar la subcarpeta por una junction.
            CreateJunction(nested, movedNested);
            junctionCreated = true;

            var strategy = new WindowsFileDeletionStrategy(
                new FixedLocationProvider(approvedRoot)
            );

            CleanupExecutionItemResult result = strategy.Delete(candidate);

            Assert.Equal(CleanupExecutionStatus.Rejected, result.Status);

            Assert.Contains(
                "enlace",
                result.Message,
                StringComparison.OrdinalIgnoreCase
            );

            // El archivo original debe seguir existiendo en su destino real.
            Assert.True(File.Exists(
                Path.Combine(movedNested, "candidate.tmp")
            ));
        }
        finally
        {
            // Quitar primero la junction, nunca su destino.
            if (junctionCreated && Directory.Exists(nested))
            {
                Directory.Delete(nested, recursive: false);
            }

            if (Directory.Exists(movedNested))
            {
                Directory.Delete(movedNested, recursive: true);
            }

            if (Directory.Exists(approvedRoot))
            {
                Directory.Delete(approvedRoot, recursive: true);
            }

            if (Directory.Exists(parent))
            {
                Directory.Delete(parent, recursive: true);
            }
        }
    }

    private static void CreateJunction(
        string linkPath,
        string targetPath)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/c mklink /J \"{linkPath}\" \"{targetPath}\"",
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using Process process = Process.Start(startInfo)
            ?? throw new InvalidOperationException(
                "No se pudo iniciar el proceso para crear la junction."
            );

        process.WaitForExit();

        Assert.True(
            process.ExitCode == 0,
            $"No se pudo crear la junction. Código: {process.ExitCode}"
        );
    }

    private static string CreateTemporaryDirectory()
    {
        string path = Path.Combine(
            Path.GetTempPath(),
            $"TempCleaner.JunctionTests.{Guid.NewGuid():N}"
        );

        Directory.CreateDirectory(path);

        return path;
    }

    private sealed class FixedLocationProvider : ICleanupLocationProvider
    {
        private readonly IReadOnlyList<ScanLocation> _locations;

        public FixedLocationProvider(string root)
        {
            _locations = new[]
            {
                new ScanLocation("Test location", root)
            };
        }

        public IReadOnlyList<ScanLocation> GetAvailableLocations()
        {
            return _locations;
        }
    }
}
