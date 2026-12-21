
using System;
using System.Collections.Generic;
using System.Linq;
using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

public sealed class DriveStorageTrendService
{
    public DriveStorageTrend Analyze(
        IEnumerable<DriveStorageSnapshot> snapshots)
    {
        ArgumentNullException.ThrowIfNull(snapshots);

        var items = snapshots.ToList();

        if (items.Count == 0)
        {
            throw new ArgumentException(
                "Se necesita al menos una medición para analizar.",
                nameof(snapshots));
        }

        if (items.Any(snapshot => snapshot is null))
        {
            throw new ArgumentException(
                "El historial contiene mediciones nulas.",
                nameof(snapshots));
        }

        string driveName = items[0].DriveName;

        if (string.IsNullOrWhiteSpace(driveName))
        {
            throw new ArgumentException(
                "El nombre de la unidad es obligatorio.",
                nameof(snapshots));
        }

        if (items.Any(snapshot =>
            !string.Equals(
                snapshot.DriveName,
                driveName,
                StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException(
                "Todas las mediciones deben pertenecer a la misma unidad.",
                nameof(snapshots));
        }

        foreach (DriveStorageSnapshot snapshot in items)
        {
            if (snapshot.CapturedAtUtc.Kind != DateTimeKind.Utc)
            {
                throw new ArgumentException(
                    "Todas las fechas deben estar expresadas en UTC.",
                    nameof(snapshots));
            }

            if (snapshot.TotalBytes <= 0 ||
                snapshot.FreeBytes < 0 ||
                snapshot.FreeBytes > snapshot.TotalBytes)
            {
                throw new ArgumentException(
                    "El historial contiene valores de almacenamiento inválidos.",
                    nameof(snapshots));
            }
        }

        var ordered = items
            .OrderBy(snapshot => snapshot.CapturedAtUtc)
            .ToList();

        DriveStorageSnapshot first = ordered[0];
        DriveStorageSnapshot last = ordered[^1];

        DriveStorageTrendDirection direction;

        if (ordered.Count < 2)
        {
            direction = DriveStorageTrendDirection.InsufficientData;
        }
        else if (last.UsagePercent > first.UsagePercent)
        {
            direction = DriveStorageTrendDirection.Increasing;
        }
        else if (last.UsagePercent < first.UsagePercent)
        {
            direction = DriveStorageTrendDirection.Decreasing;
        }
        else
        {
            direction = DriveStorageTrendDirection.Stable;
        }

        return new DriveStorageTrend(
            DriveName: driveName,
            StartUtc: first.CapturedAtUtc,
            EndUtc: last.CapturedAtUtc,
            SamplesCount: ordered.Count,
            StartUsedBytes: first.UsedBytes,
            EndUsedBytes: last.UsedBytes,
            StartFreeBytes: first.FreeBytes,
            EndFreeBytes: last.FreeBytes,
            StartUsagePercent: first.UsagePercent,
            EndUsagePercent: last.UsagePercent,
            Direction: direction
        );
    }
}
