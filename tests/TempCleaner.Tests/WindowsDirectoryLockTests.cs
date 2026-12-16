
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Xunit;

namespace TempCleaner.Tests;

public sealed class WindowsDirectoryLockTests
{
    private const uint FileListDirectory = 0x00000001;
    private const uint FileReadAttributes = 0x00000080;

    private const uint FileShareRead = 0x00000001;
    private const uint FileShareWrite = 0x00000002;

    private const uint OpenExisting = 3;

    private const uint FileFlagOpenReparsePoint = 0x00200000;
    private const uint FileFlagBackupSemantics = 0x02000000;

    [Fact]
    public void DirectoryHandle_WithoutShareDelete_PreventsDirectoryMove()
    {
        if (!OperatingSystem.IsWindows())
            return;

        string root = Path.Combine(
            Path.GetTempPath(),
            $"TempCleaner.DirectoryLockTests.{Guid.NewGuid():N}"
        );

        string originalDirectory = Path.Combine(root, "Original");
        string movedDirectory = Path.Combine(root, "Moved");

        Directory.CreateDirectory(originalDirectory);

        try
        {
            using SafeFileHandle handle = CreateFileW(
                originalDirectory,
                FileListDirectory | FileReadAttributes,
                FileShareRead | FileShareWrite,
                IntPtr.Zero,
                OpenExisting,
                FileFlagOpenReparsePoint | FileFlagBackupSemantics,
                IntPtr.Zero
            );

            Assert.False(
                handle.IsInvalid,
                new Win32Exception(Marshal.GetLastWin32Error()).Message
            );

            // La carpeta permanece abierta sin compartir DELETE.
            // El intento de renombrarla debe fallar.
            Exception? moveException = Record.Exception(
                () => Directory.Move(originalDirectory, movedDirectory)
            );

            Assert.NotNull(moveException);

            Assert.True(Directory.Exists(originalDirectory));
            Assert.False(Directory.Exists(movedDirectory));
        }
        finally
        {
            // Se limpian exclusivamente las carpetas de esta prueba.
            if (Directory.Exists(originalDirectory))
                Directory.Delete(originalDirectory, recursive: true);

            if (Directory.Exists(movedDirectory))
                Directory.Delete(movedDirectory, recursive: true);

            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    [DllImport(
        "kernel32.dll",
        CharSet = CharSet.Unicode,
        SetLastError = true,
        EntryPoint = "CreateFileW")]
    private static extern SafeFileHandle CreateFileW(
        string fileName,
        uint desiredAccess,
        uint shareMode,
        IntPtr securityAttributes,
        uint creationDisposition,
        uint flagsAndAttributes,
        IntPtr templateFile
    );
}
