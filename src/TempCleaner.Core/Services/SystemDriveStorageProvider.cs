
using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

public sealed class SystemDriveStorageProvider : IDriveStorageProvider
{
    public IReadOnlyList<DriveStorageSnapshot> GetCurrentSnapshots()
    {
        var snapshots = new List<DriveStorageSnapshot>();

        DateTime capturedAtUtc = DateTime.UtcNow;

        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            try
            {
                if (!drive.IsReady)
                    continue;

                long totalBytes = drive.TotalSize;
                long freeBytes = drive.TotalFreeSpace;

                if (totalBytes <= 0 ||
                    freeBytes < 0 ||
                    freeBytes > totalBytes)
                {
                    continue;
                }

                var snapshot = new DriveStorageSnapshot(
                    drive.Name,
                    capturedAtUtc,
                    totalBytes,
                    freeBytes
                );

                snapshots.Add(snapshot);
            }
            catch (IOException)
            {
                // La unidad dejó de estar disponible.
            }
            catch (UnauthorizedAccessException)
            {
                // No se tienen permisos de acceso.
            }
            catch (SecurityException)
            {
                // Acceso restringido por seguridad.
            }
        }

        return snapshots.AsReadOnly();
    }
}
