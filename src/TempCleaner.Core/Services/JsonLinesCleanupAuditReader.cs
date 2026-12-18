
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

public sealed class JsonLinesCleanupAuditReader
{
    private const string LogFileName = "cleanup-audit.jsonl";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters =
        {
            new JsonStringEnumConverter()
        }
    };

    private readonly string _directoryPath;

    public string LogFilePath =>
        Path.Combine(_directoryPath, LogFileName);

    public JsonLinesCleanupAuditReader(string? directoryPath = null)
    {
        if (string.IsNullOrWhiteSpace(directoryPath))
        {
            string localAppData = Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData
            );

            if (string.IsNullOrWhiteSpace(localAppData))
            {
                throw new InvalidOperationException(
                    "No se pudo determinar la carpeta LocalAppData."
                );
            }

            _directoryPath = Path.Combine(
                localAppData,
                "TempCleaner",
                "Logs"
            );
        }
        else
        {
            _directoryPath = Path.GetFullPath(directoryPath);
        }
    }

    public IReadOnlyList<CleanupAuditRecord> ReadAll()
    {
        if (!File.Exists(LogFilePath))
        {
            return Array.Empty<CleanupAuditRecord>();
        }

        var records = new List<CleanupAuditRecord>();

        int lineNumber = 0;

        foreach (string line in File.ReadLines(
            LogFilePath,
            Encoding.UTF8))
        {
            lineNumber++;

            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            CleanupAuditRecord? record;

            try
            {
                record = JsonSerializer.Deserialize<CleanupAuditRecord>(
                    line,
                    SerializerOptions
                );
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException(
                    $"El registro de auditoría de la línea {lineNumber} " +
                    "no contiene JSON válido. El archivo original " +
                    "no fue modificado.",
                    ex
                );
            }

            if (record is null)
            {
                throw new InvalidDataException(
                    $"El registro de la línea {lineNumber} está vacío."
                );
            }

            if (record.OperationId == Guid.Empty)
            {
                throw new InvalidDataException(
                    $"El registro de la línea {lineNumber} " +
                    "tiene un OperationId inválido."
                );
            }

            if (record.TimestampUtc.Kind != DateTimeKind.Utc)
            {
                throw new InvalidDataException(
                    $"El registro de la línea {lineNumber} " +
                    "no contiene una fecha UTC válida."
                );
            }

            if (string.IsNullOrWhiteSpace(record.FullPath))
            {
                throw new InvalidDataException(
                    $"El registro de la línea {lineNumber} " +
                    "no contiene una ruta válida."
                );
            }

            records.Add(record);
        }

        return records.AsReadOnly();
    }
}
