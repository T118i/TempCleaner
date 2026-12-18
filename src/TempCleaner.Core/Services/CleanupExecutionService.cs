
using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

public sealed class CleanupExecutionService
{
    private readonly IFileDeletionStrategy _deletionStrategy;
    private readonly ICleanupAuditLog _auditLog;

    public CleanupExecutionService(
        IFileDeletionStrategy deletionStrategy,
        ICleanupAuditLog auditLog)
    {
        _deletionStrategy = deletionStrategy
            ?? throw new ArgumentNullException(nameof(deletionStrategy));

        _auditLog = auditLog
            ?? throw new ArgumentNullException(nameof(auditLog));
    }

    public Task<CleanupExecutionReport> ExecuteAsync(
        CleanupPlan plan,
        bool userConfirmed,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);

        return Task.Run(
            () => Execute(plan, userConfirmed, cancellationToken)
        );
    }

    private CleanupExecutionReport Execute(
        CleanupPlan plan,
        bool userConfirmed,
        CancellationToken cancellationToken)
    {
        Guid operationId = Guid.NewGuid();

        var results = new List<CleanupExecutionItemResult>();

        foreach (ValidatedFile item in plan.Items)
        {
            ScannedFile file = item.ClassifiedFile.File;

            bool isPotentialCandidate =
                item.ClassifiedFile.Category ==
                CleanupCategory.PotentialCandidate;

            bool passedValidation =
                item.ValidationResult.IsEligibleForConfirmation;

            if (!isPotentialCandidate || !passedValidation)
            {
                var rejectedResult = CreateResult(
                    item,
                    CleanupExecutionStatus.Rejected,
                    "El archivo no superó las condiciones de autorización."
                );

                results.Add(
                    AppendItemResult(operationId, rejectedResult)
                );

                continue;
            }

            if (!userConfirmed)
            {
                var notConfirmedResult = CreateResult(
                    item,
                    CleanupExecutionStatus.NotConfirmed,
                    "El usuario no confirmó la operación."
                );

                results.Add(
                    AppendItemResult(operationId, notConfirmedResult)
                );

                continue;
            }

            if (cancellationToken.IsCancellationRequested)
            {
                var cancelledResult = CreateResult(
                    item,
                    CleanupExecutionStatus.Cancelled,
                    "La operación fue cancelada."
                );

                results.Add(
                    AppendItemResult(operationId, cancelledResult)
                );

                continue;
            }

            // PRIMERO: registrar la intención.
            var intentRecord = new CleanupAuditRecord(
                operationId,
                DateTime.UtcNow,
                CleanupAuditEventType.DeleteIntent,
                file.Name,
                file.FullPath,
                file.SizeBytes,
                null,
                "Se registró la intención. Todavía no se intentó eliminar el archivo."
            );

            try
            {
                _auditLog.Append(intentRecord);
            }
            catch (Exception ex)
            {
                // Fail closed: no se llama a la estrategia de eliminación.
                var failedResult = CreateResult(
                    item,
                    CleanupExecutionStatus.Failed,
                    $"No se pudo registrar la intención de eliminación. " +
                    $"No se intentó eliminar el archivo. Detalle: {ex.Message}"
                );

                results.Add(
                    AppendItemResult(operationId, failedResult)
                );

                continue;
            }

            // SEGUNDO: ejecutar la operación.
            CleanupExecutionItemResult deletionResult;

            try
            {
                deletionResult = _deletionStrategy.Delete(
                    item,
                    cancellationToken
                );
            }
            catch (OperationCanceledException)
            {
                deletionResult = CreateResult(
                    item,
                    CleanupExecutionStatus.Cancelled,
                    "La operación fue cancelada."
                );
            }
            catch (Exception ex)
            {
                deletionResult = CreateResult(
                    item,
                    CleanupExecutionStatus.Failed,
                    $"Error durante la ejecución: {ex.Message}"
                );
            }

            // TERCERO: registrar el resultado.
            var resultRecord = new CleanupAuditRecord(
                operationId,
                DateTime.UtcNow,
                CleanupAuditEventType.DeleteResult,
                deletionResult.FileName,
                deletionResult.FullPath,
                deletionResult.SizeBytes,
                deletionResult.Status,
                deletionResult.Message
            );

            try
            {
                _auditLog.Append(resultRecord);
            }
            catch (Exception ex)
            {
                // No afirmar que no se eliminó: la operación ya pudo ocurrir.
                deletionResult = deletionResult with
                {
                    Message =
                        $"{deletionResult.Message} " +
                        $"ADVERTENCIA: no se pudo guardar el resultado " +
                        $"en el registro de auditoría: {ex.Message}"
                };
            }

            results.Add(deletionResult);
        }

        return new CleanupExecutionReport(results);
    }

    private CleanupExecutionItemResult AppendItemResult(
        Guid operationId,
        CleanupExecutionItemResult result)
    {
        var auditRecord = new CleanupAuditRecord(
            operationId,
            DateTime.UtcNow,
            CleanupAuditEventType.ItemResult,
            result.FileName,
            result.FullPath,
            result.SizeBytes,
            result.Status,
            result.Message
        );

        try
        {
            _auditLog.Append(auditRecord);

            return result;
        }
        catch (Exception ex)
        {
            // La operación no debe cambiar de estado
            // porque haya fallado el registro de auditoría.

            return result with
            {
                Message =
                    $"{result.Message} " +
                    $"ADVERTENCIA: no se pudo guardar el resultado " +
                    $"en el registro de auditoría: {ex.Message}"
            };
        }
    }

    private static CleanupExecutionItemResult CreateResult(
        ValidatedFile item,
        CleanupExecutionStatus status,
        string message)
    {
        return new CleanupExecutionItemResult(
            item.ClassifiedFile.File.Name,
            item.ClassifiedFile.File.FullPath,
            item.ClassifiedFile.File.SizeBytes,
            status,
            message
        );
    }
}
