
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

internal sealed record WindowsFileSnapshot(
    FileIdentity Identity,
    long SizeBytes,
    DateTime LastWriteTimeUtc
);

internal static class WindowsFileIdentityReader
{
    private const uint FileReadAttributes = 0x00000080;

    private const uint FileShareRead = 0x00000001;
    private const uint FileShareWrite = 0x00000002;
    private const uint FileShareDelete = 0x00000004;

    private const uint OpenExisting = 3;

    private const uint FileFlagOpenReparsePoint = 0x00200000;

    private const uint FileAttributeDirectory = 0x00000010;
    private const uint FileAttributeReparsePoint = 0x00000400;

    internal static WindowsFileSnapshot? TryRead(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            string normalizedPath = Path.GetFullPath(path);

            string nativePath = ToExtendedPath(normalizedPath);

            using SafeFileHandle handle = CreateFileW(
                nativePath,
                FileReadAttributes,
                FileShareRead | FileShareWrite | FileShareDelete,
                IntPtr.Zero,
                OpenExisting,
                FileFlagOpenReparsePoint,
                IntPtr.Zero
            );

            if (handle.IsInvalid)
            {
                return null;
            }

            if (!GetFileInformationByHandle(
                handle,
                out ByHandleFileInformation information))
            {
                return null;
            }

            // No aceptar carpetas ni enlaces simbólicos.
            if ((information.FileAttributes &
                 (FileAttributeDirectory | FileAttributeReparsePoint)) != 0)
            {
                return null;
            }

            ulong fileIndex =
                ((ulong)information.FileIndexHigh << 32)
                | information.FileIndexLow;

            long sizeBytes =
                ((long)information.FileSizeHigh << 32)
                | information.FileSizeLow;

            long fileTime =
                ((long)information.LastWriteTime.HighDateTime << 32)
                | information.LastWriteTime.LowDateTime;

            DateTime lastModifiedUtc =
                DateTime.FromFileTimeUtc(fileTime);

            var identity = new FileIdentity(
                information.VolumeSerialNumber,
                fileIndex,
                information.NumberOfLinks
            );

            return new WindowsFileSnapshot(
                identity,
                sizeBytes,
                lastModifiedUtc
            );
        }
        catch (Exception ex) when (
            ex is ArgumentException
            or IOException
            or NotSupportedException
            or System.Security.SecurityException)
        {
            return null;
        }
    }

    private static string ToExtendedPath(string path)
    {
        if (path.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            return path;
        }

        // Compatibilidad con rutas UNC.
        if (path.StartsWith(@"\\", StringComparison.Ordinal))
        {
            return @"\\?\UNC\" + path[2..];
        }

        return @"\\?\" + path;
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

    [DllImport(
        "kernel32.dll",
        SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandle(
        SafeFileHandle handle,
        out ByHandleFileInformation information
    );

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
