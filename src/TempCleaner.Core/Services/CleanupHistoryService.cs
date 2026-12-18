
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

public sealed class CleanupHistoryService
{
    private readonly JsonLinesCleanupAuditReader _reader;

    public CleanupHistoryService(
        JsonLinesCleanupAuditReader reader)
    {
        _reader = reader
            ?? throw new ArgumentNullException(nameof(reader));
    }

    public IReadOnlyList<CleanupHistoryEntry> GetHistory()
    {
        IReadOnlyList<CleanupAuditRecord> records =
            _reader.ReadAll();

        if (records.Count == 0)
        {
            return Array.Empty<CleanupHistoryEntry>();
        }

        List<CleanupHistoryEntry> history = records
            .GroupBy(record => record.OperationId)
            .Select(CreateHistoryEntry)
            .OrderByDescending(entry => entry.StartedAtUtc)
            .ThenByDescending(entry => entry.LastEventAtUtc)
            .ToList();

        return history.AsReadOnly();
    }

    private static CleanupHistoryEntry CreateHistoryEntry(
        IGrouping<Guid, CleanupAuditRecord> operation)
    {
        List<CleanupAuditRecord> operationRecords =
            operation.ToList();

        DateTime startedAtUtc = operationRecords.Min(
            record => record.TimestampUtc
        );

        DateTime lastEventAtUtc = operationRecords.Max(
            record => record.TimestampUtc
        );

        var items = new List<CleanupHistoryItem>();

        // Guarda la posición de las intenciones pendientes.
        // Una intención se relacionará con su resultado
        // utilizando la ruta completa del archivo.
        var pendingIntents =
            new Dictionary<string, Queue<int>>(
                StringComparer.OrdinalIgnoreCase
            );

        foreach (CleanupAuditRecord record in operationRecords)
        {
            switch (record.EventType)
            {
                case CleanupAuditEventType.DeleteIntent:
                {
                    var historyItem = new CleanupHistoryItem(
                        record.FileName,
                        record.FullPath,
                        record.SizeBytes,
                        null,
                        record.Message,
                        record.TimestampUtc
                    );

                    int itemIndex = items.Count;

                    items.Add(historyItem);

                    if (!pendingIntents.TryGetValue(
                        record.FullPath,
                        out Queue<int>? pendingQueue))
                    {
                        pendingQueue = new Queue<int>();

                        pendingIntents.Add(
                            record.FullPath,
                            pendingQueue
                        );
                    }

                    pendingQueue.Enqueue(itemIndex);

                    break;
                }

                case CleanupAuditEventType.DeleteResult:
                {
                    var historyItem = new CleanupHistoryItem(
                        record.FileName,
                        record.FullPath,
                        record.SizeBytes,
                        record.Status,
                        record.Message,
                        record.TimestampUtc
                    );

                    // Buscar una intención anterior del mismo archivo.
                    if (pendingIntents.TryGetValue(
                        record.FullPath,
                        out Queue<int>? pendingQueue) &&
                        pendingQueue.Count > 0)
                    {
                        int itemIndex = pendingQueue.Dequeue();

                        // Reemplazar la intención por el resultado.
                        items[itemIndex] = historyItem;

                        if (pendingQueue.Count == 0)
                        {
                            pendingIntents.Remove(record.FullPath);
                        }
                    }
                    else
                    {
                        // Compatibilidad con resultados históricos
                        // que no tengan una intención asociada.
                        items.Add(historyItem);
                    }

                    break;
                }

                case CleanupAuditEventType.ItemResult:
                {
                    var historyItem = new CleanupHistoryItem(
                        record.FileName,
                        record.FullPath,
                        record.SizeBytes,
                        record.Status,
                        record.Message,
                        record.TimestampUtc
                    );

                    items.Add(historyItem);

                    break;
                }

                default:
                    throw new InvalidDataException(
                        $"Tipo de evento de auditoría desconocido: " +
                        $"{record.EventType}."
                    );
            }
        }

        return new CleanupHistoryEntry(
            operation.Key,
            startedAtUtc,
            lastEventAtUtc,
            items
        );
    }
}
