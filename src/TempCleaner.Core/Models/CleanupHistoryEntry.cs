
using System.Linq;

namespace TempCleaner.Core.Models;

public sealed class CleanupHistoryEntry
{
    public Guid OperationId { get; }

    public DateTime StartedAtUtc { get; }

    public DateTime LastEventAtUtc { get; }

    public IReadOnlyList<CleanupHistoryItem> Items { get; }

    // Cantidad total de archivos de la operación.
    public int TotalFileCount => Items.Count;

    // Resultados agrupados por estado.
    public int DeletedCount =>
        Count(CleanupExecutionStatus.Deleted);

    public int RejectedCount =>
        Count(CleanupExecutionStatus.Rejected);

    public int FailedCount =>
        Count(CleanupExecutionStatus.Failed);

    public int NotConfirmedCount =>
        Count(CleanupExecutionStatus.NotConfirmed);

    public int CancelledCount =>
        Count(CleanupExecutionStatus.Cancelled);

    // Intenciones que no tienen un resultado registrado.
    public int IncompleteCount =>
        Items.Count(item => item.IsIncomplete);

    // Tamaño de los archivos cuya eliminación fue informada
    // como exitosa. No equivale necesariamente al espacio
    // libre recuperado real del disco.
    public long DeletedBytes =>
        Items
            .Where(item =>
                item.Status == CleanupExecutionStatus.Deleted)
            .Sum(item => item.SizeBytes);

    public bool HasWarnings =>
        RejectedCount > 0 ||
        FailedCount > 0 ||
        CancelledCount > 0 ||
        IncompleteCount > 0;

    public CleanupHistoryEntry(
        Guid operationId,
        DateTime startedAtUtc,
        DateTime lastEventAtUtc,
        IEnumerable<CleanupHistoryItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        if (operationId == Guid.Empty)
        {
            throw new ArgumentException(
                "El identificador de operación no puede estar vacío.",
                nameof(operationId)
            );
        }

        if (startedAtUtc.Kind != DateTimeKind.Utc ||
            lastEventAtUtc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException(
                "Las fechas del historial deben estar expresadas en UTC."
            );
        }

        if (lastEventAtUtc < startedAtUtc)
        {
            throw new ArgumentException(
                "La última fecha no puede ser anterior al inicio."
            );
        }

        CleanupHistoryItem[] itemSnapshot = items.ToArray();

        if (itemSnapshot.Length == 0)
        {
            throw new ArgumentException(
                "Una operación debe contener al menos un archivo.",
                nameof(items)
            );
        }

        OperationId = operationId;
        StartedAtUtc = startedAtUtc;
        LastEventAtUtc = lastEventAtUtc;

        Items = Array.AsReadOnly(itemSnapshot);
    }

    private int Count(CleanupExecutionStatus status)
    {
        return Items.Count(item => item.Status == status);
    }
}
