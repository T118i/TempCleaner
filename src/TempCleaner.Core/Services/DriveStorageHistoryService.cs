
using System;
using System.Collections.Generic;
using System.Linq;
using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

public sealed class DriveStorageHistoryService
{
    private readonly JsonLinesDriveStorageLog _storageLog;

    public DriveStorageHistoryService(
        JsonLinesDriveStorageLog storageLog)
    {
        _storageLog = storageLog
            ?? throw new ArgumentNullException(nameof(storageLog));
    }

    // RECUPERAR TODAS LAS MEDICIONES
    // Ordenadas desde la más antigua hasta la más reciente.
    public IReadOnlyList<DriveStorageSnapshot> GetHistory()
    {
        return _storageLog
            .ReadAll()
            .OrderBy(snapshot => snapshot.CapturedAtUtc)
            .ThenBy(
                snapshot => snapshot.DriveName,
                StringComparer.OrdinalIgnoreCase
            )
            .ToList()
            .AsReadOnly();
    }

    // RECUPERAR EL HISTORIAL DE UNA UNIDAD ESPECÍFICA
    public IReadOnlyList<DriveStorageSnapshot> GetHistoryForDrive(
        string driveName)
    {
        if (string.IsNullOrWhiteSpace(driveName))
        {
            throw new ArgumentException(
                "El nombre de la unidad es obligatorio.",
                nameof(driveName)
            );
        }

        return _storageLog
            .ReadAll()
            .Where(snapshot =>
                string.Equals(
                    snapshot.DriveName,
                    driveName.Trim(),
                    StringComparison.OrdinalIgnoreCase
                )
            )
            .OrderBy(snapshot => snapshot.CapturedAtUtc)
            .ToList()
            .AsReadOnly();
    }

    public IReadOnlyList<DriveStorageSnapshot> GetHistoryForDrive(
        string driveName,
        DateTime fromUtc,
        DateTime toUtc)
    {
        if (string.IsNullOrWhiteSpace(driveName))
        {
            throw new ArgumentException(
                "El nombre de la unidad es obligatorio.",
                nameof(driveName));
        }

        if (fromUtc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException(
                "La fecha inicial debe estar expresada en UTC.",
                nameof(fromUtc));
        }

        if (toUtc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException(
                "La fecha final debe estar expresada en UTC.",
                nameof(toUtc));
        }

        if (fromUtc > toUtc)
        {
            throw new ArgumentException(
                "La fecha inicial no puede ser posterior a la fecha final.");
        }

        return _storageLog
            .ReadAll()
            .Where(snapshot =>
                string.Equals(
                    snapshot.DriveName,
                    driveName.Trim(),
                    StringComparison.OrdinalIgnoreCase))
            .Where(snapshot =>
                snapshot.CapturedAtUtc >= fromUtc &&
                snapshot.CapturedAtUtc <= toUtc)
            .OrderBy(snapshot => snapshot.CapturedAtUtc)
            .ToList()
            .AsReadOnly();
    }


    // OBTENER LA ÚLTIMA MEDICIÓN DE CADA UNIDAD
    public IReadOnlyList<DriveStorageSnapshot> GetLatestSnapshots()
    {
        return _storageLog
            .ReadAll()
            .GroupBy(
                snapshot => snapshot.DriveName,
                StringComparer.OrdinalIgnoreCase
            )
            .Select(group =>
                group
                    .OrderBy(snapshot => snapshot.CapturedAtUtc)
                    .Last()
            )
            .OrderBy(
                snapshot => snapshot.DriveName,
                StringComparer.OrdinalIgnoreCase
            )
            .ToList()
            .AsReadOnly();
    }
}
