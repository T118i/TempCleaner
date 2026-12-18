
using System;
using System.Collections.Generic;
using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

public sealed class DriveStorageCaptureService
{
    private readonly IDriveStorageProvider _storageProvider;
    private readonly JsonLinesDriveStorageLog _storageLog;

    public DriveStorageCaptureService(
        IDriveStorageProvider storageProvider,
        JsonLinesDriveStorageLog storageLog)
    {
        _storageProvider = storageProvider
            ?? throw new ArgumentNullException(nameof(storageProvider));

        _storageLog = storageLog
            ?? throw new ArgumentNullException(nameof(storageLog));
    }

    public IReadOnlyList<DriveStorageSnapshot> CaptureAndSave()
    {
        IReadOnlyList<DriveStorageSnapshot> snapshots =
            _storageProvider.GetCurrentSnapshots();

        foreach (DriveStorageSnapshot snapshot in snapshots)
        {
            _storageLog.Append(snapshot);
        }

        return snapshots;
    }
}
