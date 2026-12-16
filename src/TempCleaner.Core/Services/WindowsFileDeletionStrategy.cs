
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

public sealed class WindowsFileDeletionStrategy : IFileDeletionStrategy
{
    private const uint DeleteAccess = 0x00010000;
    private const uint FileReadAttributes = 0x00000080;
    private const uint FileListDirectory = 0x00000001;

    private const uint FileShareRead = 0x00000001;
    private const uint FileShareWrite = 0x00000002;

    private const uint OpenExisting = 3;

    private const uint FileFlagOpenReparsePoint = 0x00200000;
    private const uint FileFlagBackupSemantics = 0x02000000;

    private const uint FileAttributeReadOnly = 0x00000001;
    private const uint FileAttributeDirectory = 0x00000010;
    private const uint FileAttributeReparsePoint = 0x00000400;

    private const int FileDispositionInfoClass = 4;

    private readonly ICleanupLocationProvider _locationProvider;
    private readonly TimeSpan _minimumAge;

    public WindowsFileDeletionStrategy(
        ICleanupLocationProvider locationProvider,
        TimeSpan? minimumAge = null)
    {
        _locationProvider = locationProvider
            ?? throw new ArgumentNullException(nameof(locationProvider));

        _minimumAge = minimumAge ?? TimeSpan.FromDays(7);

        if (_minimumAge < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumAge));
        }
    }

    public CleanupExecutionItemResult Delete(
        ValidatedFile file,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);

        ScannedFile scannedFile = file.ClassifiedFile.File;

        try
        {
            using var directoryLocks = new SafeHandleCollection();

            cancellationToken.ThrowIfCancellationRequested();

            if (!OperatingSystem.IsWindows())
            {
                return Reject(file, "Esta estrategia solo funciona en Windows.");
            }

            if (file.ClassifiedFile.Category != CleanupCategory.PotentialCandidate)
            {
                return Reject(file, "El archivo no es un candidato potencial.");
            }

            if (!file.ValidationResult.IsEligibleForConfirmation)
            {
                return Reject(file, "El archivo no superó la validación previa.");
            }

            FileIdentity? expectedIdentity = scannedFile.Identity;

            if (expectedIdentity is null)
            {
                return Reject(file, "El archivo no tiene una identidad capturada.");
            }

            if (expectedIdentity.LinkCount != 1)
            {
                return Reject(file, "El archivo tiene varios enlaces físicos.");
            }

            if (!IsAllowedExtension(scannedFile.FullPath))
            {
                return Reject(file, "La extensión del archivo no está permitida.");
            }

            string fullPath = Path.GetFullPath(scannedFile.FullPath);

            string? approvedRoot = FindApprovedRoot(fullPath);

            if (approvedRoot is null)
            {
                return Reject(file, "El archivo está fuera de las ubicaciones autorizadas.");
            }

            if (!IsNtfsVolume(fullPath))
            {
                return Reject(file, "Por seguridad, esta versión solo admite volúmenes NTFS.");
            }

            cancellationToken.ThrowIfCancellationRequested();

            // Bloquear todos los directorios desde la raíz del volumen
            // hasta la ubicación autorizada.
            string? fileDirectory = Path.GetDirectoryName(fullPath);

            if (string.IsNullOrWhiteSpace(fileDirectory))
            {
                return Reject(file, "No se pudo determinar la carpeta del archivo.");
            }

            bool directoryIsAuthorized =
                PathsEqual(fileDirectory, approvedRoot) ||
                IsStrictlyInside(fileDirectory, approvedRoot);

            if (!directoryIsAuthorized)
            {
                return Reject(file, "La carpeta del archivo está fuera de la ubicación autorizada.");
            }

            if (!TryLockDirectoryChain(
                fileDirectory,
                directoryLocks,
                out string lockError))
            {
                return Reject(file, lockError);
            }

            cancellationToken.ThrowIfCancellationRequested();

            // Abrir el archivo de forma exclusiva solicitando DELETE.
            using SafeFileHandle fileHandle = CreateFileW(
                ToExtendedPath(fullPath),
                DeleteAccess | FileReadAttributes,
                0,
                IntPtr.Zero,
                OpenExisting,
                FileFlagOpenReparsePoint,
                IntPtr.Zero
            );

            if (fileHandle.IsInvalid)
            {
                int error = Marshal.GetLastWin32Error();

                return Reject(
                    file,
                    $"Windows no permitió abrir el archivo de forma exclusiva. Código: {error}."
                );
            }

            if (!GetFileInformationByHandle(
                fileHandle,
                out ByHandleFileInformation info))
            {
                return Fail(file, "No se pudo verificar la identidad del archivo.");
            }

            if ((info.FileAttributes &
                 (FileAttributeDirectory |
                  FileAttributeReparsePoint |
                  FileAttributeReadOnly)) != 0)
            {
                return Reject(
                    file,
                    "El archivo es una carpeta, un enlace o tiene atributo de solo lectura."
                );
            }

            ulong fileIndex =
                ((ulong)info.FileIndexHigh << 32) | info.FileIndexLow;

            long sizeBytes =
                ((long)info.FileSizeHigh << 32) | info.FileSizeLow;

            long fileTime =
                ((long)info.LastWriteTime.HighDateTime << 32)
                | info.LastWriteTime.LowDateTime;

            if (sizeBytes < 0)
            {
                return Reject(file, "El tamaño del archivo no es válido.");
            }

            DateTime lastWriteTimeUtc = DateTime.FromFileTimeUtc(fileTime);

            var actualIdentity = new FileIdentity(
                info.VolumeSerialNumber,
                fileIndex,
                info.NumberOfLinks
            );

            // Comparar identidad obtenida durante el análisis.
            if (actualIdentity != expectedIdentity)
            {
                return Reject(file, "La identidad del archivo cambió desde el análisis.");
            }

            if (info.NumberOfLinks != 1)
            {
                return Reject(file, "El archivo tiene varios enlaces físicos.");
            }

            if (sizeBytes != scannedFile.SizeBytes)
            {
                return Reject(file, "El tamaño del archivo cambió.");
            }

            if (lastWriteTimeUtc != scannedFile.LastModifiedUtc.ToUniversalTime())
            {
                return Reject(file, "La fecha de modificación cambió.");
            }

            DateTime nowUtc = DateTime.UtcNow;

            if (lastWriteTimeUtc > nowUtc ||
                nowUtc - lastWriteTimeUtc < _minimumAge)
            {
                return Reject(file, "El archivo no cumple la antigüedad mínima.");
            }

            // Obtener la ruta final del mismo identificador abierto.
            string? finalFilePath = TryGetFinalPath(fileHandle);

            if (finalFilePath is null ||
                !PathsEqual(finalFilePath, fullPath))
            {
                return Reject(
                    file,
                    "La ruta real del archivo cambió o no coincide con la autorizada."
                );
            }

            cancellationToken.ThrowIfCancellationRequested();

            // Marcar el archivo para eliminación mediante el mismo handle.
            var disposition = new FileDispositionInfo
            {
                DeleteFile = true
            };

            bool markedForDeletion = SetFileInformationByHandle(
                fileHandle,
                FileDispositionInfoClass,
                ref disposition,
                (uint)Marshal.SizeOf<FileDispositionInfo>()
            );

            if (!markedForDeletion)
            {
                int error = Marshal.GetLastWin32Error();

                return Fail(
                    file,
                    $"Windows no pudo marcar el archivo para eliminación. Código: {error}."
                );
            }

            return new CleanupExecutionItemResult(
                scannedFile.Name,
                scannedFile.FullPath,
                sizeBytes,
                CleanupExecutionStatus.Deleted,
                "Windows aceptó marcar el archivo verificado para eliminación."
            );
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (
            ex is IOException
            or UnauthorizedAccessException
            or ArgumentException
            or NotSupportedException
            or System.Security.SecurityException
            or Win32Exception)
        {
            return Fail(file, $"No se pudo completar la operación: {ex.Message}");
        }
    }

    private string? FindApprovedRoot(string fullPath)
    {
        foreach (ScanLocation location in _locationProvider.GetAvailableLocations())
        {
            string root = Path.GetFullPath(location.RootPath);

            if (IsStrictlyInside(fullPath, root))
            {
                return root;
            }
        }

        return null;
    }

    private static bool TryLockDirectoryChain(
        string directoryPath,
        SafeHandleCollection handles,
        out string failureReason)
    {
        failureReason = string.Empty;

        string fullDirectoryPath = Path.GetFullPath(directoryPath);

        string? volumeRoot = Path.GetPathRoot(fullDirectoryPath);

        // Esta implementación solo admite rutas locales con letra de unidad.
        if (string.IsNullOrWhiteSpace(volumeRoot) ||
            volumeRoot.Length != 3 ||
            volumeRoot[1] != ':' ||
            (volumeRoot[2] != '\\' && volumeRoot[2] != '/'))
        {
            failureReason = "La ubicación no pertenece a una unidad local compatible.";
            return false;
        }

        string currentPath = volumeRoot;

        // Bloquear primero la raíz del volumen.
        if (!TryOpenAndLockDirectory(currentPath, handles, out failureReason))
        {
            return false;
        }

        string relativePath = Path.GetRelativePath(
            volumeRoot,
            fullDirectoryPath
        );

        if (relativePath == ".")
        {
            return true;
        }

        if (Path.IsPathRooted(relativePath) || relativePath == "..")
        {
            failureReason = "La ruta de la carpeta no es válida.";
            return false;
        }

        string[] segments = relativePath.Split(
            new[]
            {
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar
            },
            StringSplitOptions.RemoveEmptyEntries
        );

        // Avanzar de un directorio al siguiente manteniendo
        // abiertos todos los identificadores anteriores.
        foreach (string segment in segments)
        {
            currentPath = Path.Combine(currentPath, segment);

            if (!TryOpenAndLockDirectory(
                currentPath,
                handles,
                out failureReason))
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryOpenAndLockDirectory(
        string directoryPath,
        SafeHandleCollection handles,
        out string failureReason)
    {
        failureReason = string.Empty;

        SafeFileHandle handle = CreateFileW(
            ToExtendedPath(directoryPath),
            FileListDirectory | FileReadAttributes,
            FileShareRead | FileShareWrite,
            IntPtr.Zero,
            OpenExisting,
            FileFlagOpenReparsePoint | FileFlagBackupSemantics,
            IntPtr.Zero
        );

        bool ownershipTransferred = false;

        try
        {
            if (handle.IsInvalid)
            {
                int error = Marshal.GetLastWin32Error();

                failureReason =
                    $"No se pudo bloquear la carpeta '{directoryPath}'. Código de Windows: {error}.";

                return false;
            }

            if (!GetFileInformationByHandle(
                handle,
                out ByHandleFileInformation info))
            {
                int error = Marshal.GetLastWin32Error();

                failureReason =
                    $"No se pudieron consultar los datos de la carpeta. Código: {error}.";

                return false;
            }

            if ((info.FileAttributes & FileAttributeDirectory) == 0 ||
                (info.FileAttributes & FileAttributeReparsePoint) != 0)
            {
                failureReason =
                    $"La ruta '{directoryPath}' no es una carpeta normal o contiene un enlace.";

                return false;
            }

            string? finalPath = TryGetFinalPath(handle);

            if (finalPath is null || !PathsEqual(finalPath, directoryPath))
            {
                failureReason =
                    $"La ruta real de la carpeta '{directoryPath}' no coincide con la esperada.";

                return false;
            }

            // Transferir la propiedad del handle al conjunto.
            handles.Add(handle);
            ownershipTransferred = true;

            return true;
        }
        finally
        {
            if (!ownershipTransferred)
            {
                handle.Dispose();
            }
        }
    }

    private static bool IsStrictlyInside(string path, string root)
    {
        try
        {
            string relativePath = Path.GetRelativePath(root, path);

            if (relativePath == "." || Path.IsPathRooted(relativePath))
            {
                return false;
            }

            return relativePath != ".."
                && !relativePath.StartsWith(
                    ".." + Path.DirectorySeparatorChar,
                    StringComparison.Ordinal)
                && !relativePath.StartsWith(
                    ".." + Path.AltDirectorySeparatorChar,
                    StringComparison.Ordinal);
        }
        catch (Exception ex) when (
            ex is ArgumentException
            or IOException
            or NotSupportedException)
        {
            return false;
        }
    }

    private static bool PathsEqual(string actualPath, string expectedPath)
    {
        string actualExtended = ToExtendedPath(
            Path.GetFullPath(actualPath)
        );

        string expectedExtended = ToExtendedPath(
            Path.GetFullPath(expectedPath)
        );

        string actual = actualExtended.TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar
        );

        string expected = expectedExtended.TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar
        );

        return string.Equals(
            actual,
            expected,
            StringComparison.OrdinalIgnoreCase
        );
    }

    private static bool IsAllowedExtension(string path)
    {
        string extension = Path.GetExtension(path);

        return extension.Equals(".tmp", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".temp", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsNtfsVolume(string path)
    {
        string? root = Path.GetPathRoot(path);

        if (string.IsNullOrWhiteSpace(root))
        {
            return false;
        }

        var drive = new DriveInfo(root);

        return drive.DriveFormat.Equals(
            "NTFS",
            StringComparison.OrdinalIgnoreCase
        );
    }

    private static string ToExtendedPath(string path)
    {
        if (path.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            return path;
        }

        if (path.StartsWith(@"\\", StringComparison.Ordinal))
        {
            return @"\\?\UNC\" + path[2..];
        }

        return @"\\?\" + path;
    }

    private static string? TryGetFinalPath(SafeFileHandle handle)
    {
        var buffer = new StringBuilder(512);

        uint length = GetFinalPathNameByHandleW(
            handle,
            buffer,
            (uint)buffer.Capacity,
            0
        );

        if (length == 0 || length >= 32768)
        {
            return null;
        }

        if (length >= buffer.Capacity)
        {
            buffer = new StringBuilder((int)length + 1);

            length = GetFinalPathNameByHandleW(
                handle,
                buffer,
                (uint)buffer.Capacity,
                0
            );

            if (length == 0 || length >= buffer.Capacity)
            {
                return null;
            }
        }

        return buffer.ToString();
    }

    private static CleanupExecutionItemResult Reject(
        ValidatedFile file,
        string message)
    {
        ScannedFile scanned = file.ClassifiedFile.File;

        return new CleanupExecutionItemResult(
            scanned.Name,
            scanned.FullPath,
            scanned.SizeBytes,
            CleanupExecutionStatus.Rejected,
            message
        );
    }

    private static CleanupExecutionItemResult Fail(
        ValidatedFile file,
        string message)
    {
        ScannedFile scanned = file.ClassifiedFile.File;

        return new CleanupExecutionItemResult(
            scanned.Name,
            scanned.FullPath,
            scanned.SizeBytes,
            CleanupExecutionStatus.Failed,
            message
        );
    }

    private sealed class SafeHandleCollection : IDisposable
    {
        private readonly List<SafeFileHandle> _handles = new();

        public void Add(SafeFileHandle handle)
        {
            _handles.Add(handle);
        }

        public void Dispose()
        {
            // Liberar en orden inverso al de apertura.
            for (int index = _handles.Count - 1; index >= 0; index--)
            {
                _handles[index].Dispose();
            }

            _handles.Clear();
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

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandle(
        SafeFileHandle handle,
        out ByHandleFileInformation information
    );

    [DllImport(
        "kernel32.dll",
        CharSet = CharSet.Unicode,
        SetLastError = true,
        EntryPoint = "GetFinalPathNameByHandleW")]
    private static extern uint GetFinalPathNameByHandleW(
        SafeFileHandle handle,
        StringBuilder filePath,
        uint filePathLength,
        uint flags
    );

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetFileInformationByHandle(
        SafeFileHandle handle,
        int fileInformationClass,
        ref FileDispositionInfo fileInformation,
        uint bufferSize
    );

    [StructLayout(LayoutKind.Sequential)]
    private struct FileDispositionInfo
    {
        [MarshalAs(UnmanagedType.U1)]
        public bool DeleteFile;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeFileTime
    {
        public uint LowDateTime;
        public uint HighDateTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ByHandleFileInformation
    {
        public uint FileAttributes;

        public NativeFileTime CreationTime;
        public NativeFileTime LastAccessTime;
        public NativeFileTime LastWriteTime;

        public uint VolumeSerialNumber;

        public uint FileSizeHigh;
        public uint FileSizeLow;

        public uint NumberOfLinks;

        public uint FileIndexHigh;
        public uint FileIndexLow;
    }
}
