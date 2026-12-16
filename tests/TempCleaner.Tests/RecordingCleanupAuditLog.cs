using TempCleaner.Core.Models;
using TempCleaner.Core.Services;

namespace TempCleaner.Tests;

internal sealed class RecordingCleanupAuditLog : ICleanupAuditLog
{
    private readonly List<CleanupAuditRecord> _records = new();

    public IReadOnlyList<CleanupAuditRecord> Records => _records;

    public int AppendCalls { get; private set; }

    public int? FailOnAppendNumber { get; set; }

    public void Append(CleanupAuditRecord record)
    {
        AppendCalls++;

        if (AppendCalls == FailOnAppendNumber)
        {
            throw new IOException("Error de auditoría simulado.");
        }

        _records.Add(record);
    }
}