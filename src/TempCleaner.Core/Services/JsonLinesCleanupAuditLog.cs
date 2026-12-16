using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

public sealed class JsonLinesCleanupAuditLog : ICleanupAuditLog
{
    private const string LogFileName = "cleanup-audit.jsonl";

    private static readonly object ProcessLock = new();

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters =
        {
            new JsonStringEnumConverter()
        }
    };

    private readonly string _directoryPath;

    public string LogFilePath =>
        Path.Combine(_directoryPath, LogFileName);

    public JsonLinesCleanupAuditLog(string? directoryPath = null)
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

    public void Append(CleanupAuditRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        if (record.OperationId == Guid.Empty)
        {
            throw new ArgumentException(
                "El identificador de operación no puede estar vacío.",
                nameof(record)
            );
        }

        if (record.TimestampUtc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException(
                "La fecha del registro debe estar expresada en UTC.",
                nameof(record)
            );
        }

        if (string.IsNullOrWhiteSpace(record.FullPath))
        {
            throw new ArgumentException(
                "La ruta del archivo es obligatoria.",
                nameof(record)
            );
        }

        string json = JsonSerializer.Serialize(
            record,
            SerializerOptions
        );

        byte[] data = Encoding.UTF8.GetBytes(json + "\n");

        lock (ProcessLock)
        {
            Directory.CreateDirectory(_directoryPath);

            // FileShare.Read permite lectores, pero evita que otro
            // escritor abra simultáneamente este archivo.
            using var stream = new FileStream(
                LogFilePath,
                FileMode.Append,
                FileAccess.Write,
                FileShare.Read,
                bufferSize: 4096,
                options: FileOptions.WriteThrough
            );

            stream.Write(data);

            // Solicitar que los datos pendientes se envíen al disco.
            stream.Flush(flushToDisk: true);
        }
    }
}