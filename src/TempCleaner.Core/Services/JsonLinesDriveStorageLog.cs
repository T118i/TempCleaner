
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

public sealed class JsonLinesDriveStorageLog
{
    private const string LogFileName = "storage-history.jsonl";

    private static readonly object ProcessLock = new();

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly string _directoryPath;

    public string LogFilePath =>
        Path.Combine(_directoryPath, LogFileName);

    public JsonLinesDriveStorageLog(string? directoryPath = null)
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

    // GUARDAR UNA MEDICIÓN
    public void Append(DriveStorageSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        string? validationError = GetValidationError(snapshot);

        if (validationError is not null)
        {
            throw new ArgumentException(
                validationError,
                nameof(snapshot)
            );
        }

        string json = JsonSerializer.Serialize(
            snapshot,
            SerializerOptions
        );

        byte[] data = Encoding.UTF8.GetBytes(json + "\n");

        lock (ProcessLock)
        {
            Directory.CreateDirectory(_directoryPath);

            using var stream = new FileStream(
                LogFilePath,
                FileMode.Append,
                FileAccess.Write,
                FileShare.Read,
                bufferSize: 4096,
                options: FileOptions.WriteThrough
            );

            stream.Write(data);

            stream.Flush(flushToDisk: true);
        }
    }

    // RECUPERAR TODAS LAS MEDICIONES
    public IReadOnlyList<DriveStorageSnapshot> ReadAll()
    {
        if (!File.Exists(LogFilePath))
        {
            return Array.Empty<DriveStorageSnapshot>();
        }

        var snapshots = new List<DriveStorageSnapshot>();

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

            DriveStorageSnapshot? snapshot;

            try
            {
                snapshot =
                    JsonSerializer.Deserialize<DriveStorageSnapshot>(
                        line,
                        SerializerOptions
                    );
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException(
                    $"El registro de almacenamiento de la línea " +
                    $"{lineNumber} no contiene JSON válido.",
                    ex
                );
            }

            if (snapshot is null)
            {
                throw new InvalidDataException(
                    $"El registro de la línea {lineNumber} está vacío."
                );
            }

            string? validationError = GetValidationError(snapshot);

            if (validationError is not null)
            {
                throw new InvalidDataException(
                    $"El registro de la línea {lineNumber} " +
                    $"no es válido: {validationError}"
                );
            }

            snapshots.Add(snapshot);
        }

        return snapshots.AsReadOnly();
    }

    // VALIDAR LOS DATOS DE UNA MEDICIÓN
    private static string? GetValidationError(
        DriveStorageSnapshot snapshot)
    {
        if (string.IsNullOrWhiteSpace(snapshot.DriveName))
        {
            return "El nombre de la unidad es obligatorio.";
        }

        if (snapshot.CapturedAtUtc.Kind != DateTimeKind.Utc)
        {
            return "La fecha debe estar expresada en UTC.";
        }

        if (snapshot.TotalBytes <= 0)
        {
            return "La capacidad total debe ser mayor que cero.";
        }

        if (snapshot.FreeBytes < 0 ||
            snapshot.FreeBytes > snapshot.TotalBytes)
        {
            return "El espacio libre no puede ser negativo ni " +
                   "superar la capacidad total.";
        }

        return null;
    }
}
