
using System;
using System.Collections.Generic;
using System.Linq;
using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

public sealed class DriveStorageAlertService
{
    private const double WarningThreshold = 75d;
    private const double CriticalThreshold = 90d;

    public IReadOnlyList<DriveStorageAlert> Evaluate(
        IEnumerable<DriveStorageSnapshot> snapshots)
    {
        ArgumentNullException.ThrowIfNull(snapshots);

        var alerts = new List<DriveStorageAlert>();

        foreach (DriveStorageSnapshot snapshot in snapshots)
        {
            if (snapshot is null)
                continue;

            double usage = snapshot.UsagePercent;

            if (usage >= CriticalThreshold)
            {
                alerts.Add(new DriveStorageAlert(
                    snapshot.DriveName,
                    DriveStorageAlertLevel.Critical,
                    usage,
                    $"Uso crítico: {usage:0.0}%. Queda muy poco espacio libre."
                ));
            }
            else if (usage >= WarningThreshold)
            {
                alerts.Add(new DriveStorageAlert(
                    snapshot.DriveName,
                    DriveStorageAlertLevel.Warning,
                    usage,
                    $"Advertencia: {usage:0.0}% del almacenamiento está ocupado."
                ));
            }
        }

        return alerts
            .OrderByDescending(alert => alert.UsagePercent)
            .ToList()
            .AsReadOnly();
    }
}
