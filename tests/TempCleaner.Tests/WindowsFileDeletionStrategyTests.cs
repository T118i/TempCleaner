
using System.ComponentModel;
using System.Runtime.InteropServices;
using TempCleaner.Core.Models;
using TempCleaner.Core.Services;
using Xunit;

namespace TempCleaner.Tests;

public sealed class WindowsFileDeletionStrategyTests
{
    [Fact]
    public async Task Delete_WhenIdentityMatches_DeletesTestFile()
    {
        if (!OperatingSystem.IsWindows())
            return;

        string root = CreateTemporaryDirectory();

        try
        {
            string path = Path.Combine(root, "candidate.tmp");

            File.WriteAllText(path, "Temporary test data");
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-10));

            ValidatedFile candidate = await CreateCandidateAsync(root);

            Assert.NotNull(candidate.ClassifiedFile.File.Identity);
            Assert.Equal(
                (uint)1,
                candidate.ClassifiedFile.File.Identity!.LinkCount
            );

            var strategy = new WindowsFileDeletionStrategy(
                new FixedLocationProvider(root)
            );

            CleanupExecutionItemResult result = strategy.Delete(candidate);

            Assert.Equal(CleanupExecutionStatus.Deleted, result.Status);
            Assert.False(File.Exists(path));
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public async Task Delete_WhenFileWasReplaced_RejectsDifferentIdentity()
    {
        if (!OperatingSystem.IsWindows())
            return;

        string root = CreateTemporaryDirectory();

        try
        {
            string path = Path.Combine(root, "candidate.tmp");
            string backupPath = Path.Combine(root, "original.backup");

            File.WriteAllText(path, "Original test data");
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-10));

            ValidatedFile candidate = await CreateCandidateAsync(root);

            File.Move(path, backupPath);

            File.WriteAllText(path, "Replacement test data");

            File.SetLastWriteTimeUtc(
                path,
                candidate.ClassifiedFile.File.LastModifiedUtc
            );

            var strategy = new WindowsFileDeletionStrategy(
                new FixedLocationProvider(root)
            );

            CleanupExecutionItemResult result = strategy.Delete(candidate);

            Assert.Equal(CleanupExecutionStatus.Rejected, result.Status);

            Assert.True(File.Exists(path));
            Assert.True(File.Exists(backupPath));

            Assert.Contains(
                "identidad",
                result.Message,
                StringComparison.OrdinalIgnoreCase
            );
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public async Task Delete_WhenValidationFailed_LeavesFileUntouched()
    {
        if (!OperatingSystem.IsWindows())
            return;

        string root = CreateTemporaryDirectory();

        try
        {
            string path = Path.Combine(root, "candidate.tmp");

            File.WriteAllText(path, "Temporary test data");
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-10));

            ValidatedFile candidate = await CreateCandidateAsync(root);

            var rejectedCandidate = new ValidatedFile(
                candidate.ClassifiedFile,
                new CleanupValidationResult(
                    false,
                    "Validation rejected"
                )
            );

            var strategy = new WindowsFileDeletionStrategy(
                new FixedLocationProvider(root)
            );

            CleanupExecutionItemResult result =
                strategy.Delete(rejectedCandidate);

            Assert.Equal(CleanupExecutionStatus.Rejected, result.Status);
            Assert.True(File.Exists(path));
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public async Task Delete_WhenFileIsOutsideApprovedLocation_RejectsIt()
    {
        if (!OperatingSystem.IsWindows())
            return;

        string root = CreateTemporaryDirectory();
        string approvedRoot = CreateTemporaryDirectory();

        try
        {
            string path = Path.Combine(root, "candidate.tmp");

            File.WriteAllText(path, "Temporary test data");
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-10));

            ValidatedFile candidate = await CreateCandidateAsync(root);

            var strategy = new WindowsFileDeletionStrategy(
                new FixedLocationProvider(approvedRoot)
            );

            CleanupExecutionItemResult result = strategy.Delete(candidate);

            Assert.Equal(CleanupExecutionStatus.Rejected, result.Status);
            Assert.True(File.Exists(path));
        }
        finally
        {
            DeleteTestDirectory(root);
            DeleteTestDirectory(approvedRoot);
        }
    }

    [Fact]
    public async Task Delete_WhenExtensionIsNotAllowed_LeavesFileUntouched()
    {
        if (!OperatingSystem.IsWindows())
            return;

        string root = CreateTemporaryDirectory();

        try
        {
            string path = Path.Combine(root, "program.exe");

            File.WriteAllText(path, "Test executable placeholder");
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-10));

            ValidatedFile candidate = await CreateCandidateAsync(
                root,
                "program.exe"
            );

            var strategy = new WindowsFileDeletionStrategy(
                new FixedLocationProvider(root)
            );

            CleanupExecutionItemResult result = strategy.Delete(candidate);

            Assert.Equal(CleanupExecutionStatus.Rejected, result.Status);
            Assert.True(File.Exists(path));
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public async Task Delete_WhenFileIsReadOnly_RejectsIt()
    {
        if (!OperatingSystem.IsWindows())
            return;

        string root = CreateTemporaryDirectory();

        try
        {
            string path = Path.Combine(root, "candidate.tmp");

            File.WriteAllText(path, "Read only test data");
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-10));

            File.SetAttributes(
                path,
                File.GetAttributes(path) | FileAttributes.ReadOnly
            );

            ValidatedFile candidate = await CreateCandidateAsync(root);

            var strategy = new WindowsFileDeletionStrategy(
                new FixedLocationProvider(root)
            );

            CleanupExecutionItemResult result = strategy.Delete(candidate);

            Assert.Equal(CleanupExecutionStatus.Rejected, result.Status);
            Assert.True(File.Exists(path));

            Assert.True(
                (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0
            );
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    [Fact]
    public async Task Delete_WhenFileHasMultipleHardLinks_RejectsIt()
    {
        if (!OperatingSystem.IsWindows())
            return;

        string root = CreateTemporaryDirectory();

        try
        {
            string path = Path.Combine(root, "candidate.tmp");
            string secondPath = Path.Combine(root, "candidate-copy.tmp");

            File.WriteAllText(path, "Hard link test data");
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-10));

            // Capturar la identidad cuando todavía existe un solo enlace.
            ValidatedFile candidate = await CreateCandidateAsync(root);

            // Crear un segundo nombre para el mismo archivo físico.
            bool linkCreated = CreateHardLinkW(
                secondPath,
                path,
                IntPtr.Zero
            );

            Assert.True(
                linkCreated,
                new Win32Exception(Marshal.GetLastWin32Error()).Message
            );

            var strategy = new WindowsFileDeletionStrategy(
                new FixedLocationProvider(root)
            );

            CleanupExecutionItemResult result = strategy.Delete(candidate);

            Assert.Equal(CleanupExecutionStatus.Rejected, result.Status);

            // Ambos nombres deben seguir existiendo.
            Assert.True(File.Exists(path));
            Assert.True(File.Exists(secondPath));
        }
        finally
        {
            DeleteTestDirectory(root);
        }
    }

    private static async Task<ValidatedFile> CreateCandidateAsync(
        string root,
        string fileName = "candidate.tmp")
    {
        var scanner = new TempScanner();

        ScanResult scanResult = await scanner.ScanAsync(
            new[]
            {
                new ScanLocation("Test", root)
            }
        );

        ScannedFile scannedFile = Assert.Single(
            scanResult.Files,
            file => file.Name.Equals(
                fileName,
                StringComparison.OrdinalIgnoreCase
            )
        );

        Assert.NotNull(scannedFile.Identity);

        var classifiedFile = new ClassifiedFile(
            scannedFile,
            CleanupCategory.PotentialCandidate,
            "Test candidate"
        );

        var validationResult = new CleanupValidationResult(
            true,
            "Test validation passed"
        );

        return new ValidatedFile(
            classifiedFile,
            validationResult
        );
    }

    private static string CreateTemporaryDirectory()
    {
        string path = Path.Combine(
            Path.GetTempPath(),
            $"TempCleaner.DeletionTests.{Guid.NewGuid():N}"
        );

        Directory.CreateDirectory(path);

        return path;
    }

    private static void DeleteTestDirectory(string path)
    {
        try
        {
            if (!Directory.Exists(path))
                return;

            // Quitar atributos de solo lectura de los archivos de prueba.
            foreach (string file in Directory.EnumerateFiles(
                path,
                "*",
                SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(path, recursive: true);
        }
        catch (IOException)
        {
            // No detener las pruebas por la limpieza secundaria.
        }
        catch (UnauthorizedAccessException)
        {
            // No detener las pruebas por la limpieza secundaria.
        }
    }

    [DllImport(
        "kernel32.dll",
        CharSet = CharSet.Unicode,
        SetLastError = true,
        EntryPoint = "CreateHardLinkW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateHardLinkW(
        string fileName,
        string existingFileName,
        IntPtr securityAttributes
    );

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
