using TempCleaner.Core.Models;

namespace TempCleaner.Core.Services;

public sealed class CleanupExecutionService
{
    private readonly IFileDeletionStrategy _deletionStrategy;

    public CleanupExecutionService(
        IFileDeletionStrategy deletionStrategy)
    {
        _deletionStrategy = deletionStrategy
            ?? throw new ArgumentNullException(
                nameof(deletionStrategy));
    }

    public Task<CleanupExecutionReport> ExecuteAsync(
        CleanupPlan plan,
        bool userConfirmed,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);

        return Task.Run(
            () => Execute(
                plan,
                userConfirmed,
                cancellationToken
            )
        );
    }

    private CleanupExecutionReport Execute(
        CleanupPlan plan,
        bool userConfirmed,
        CancellationToken cancellationToken)
    {
        var results = new List<CleanupExecutionItemResult>();

        foreach (ValidatedFile item in plan.Items)
        {
            ScannedFile file = item.ClassifiedFile.File;

            bool isPotentialCandidate =
                item.ClassifiedFile.Category ==
                CleanupCategory.PotentialCandidate;

            bool passedValidation =
                item.ValidationResult.IsEligibleForConfirmation;

            // Rechazar archivos que no cumplan ambas condiciones.
            if (!isPotentialCandidate || !passedValidation)
            {
                results.Add(CreateResult(
                    item,
                    CleanupExecutionStatus.Rejected,
                    "El archivo no superó las condiciones de autorización."
                ));

                continue;
            }

            // Sin confirmación nunca se ejecuta la estrategia.
            if (!userConfirmed)
            {
                results.Add(CreateResult(
                    item,
                    CleanupExecutionStatus.NotConfirmed,
                    "El usuario no confirmó la operación."
                ));

                continue;
            }

            // Respetar la cancelación.
            if (cancellationToken.IsCancellationRequested)
            {
                results.Add(CreateResult(
                    item,
                    CleanupExecutionStatus.Cancelled,
                    "La operación fue cancelada."
                ));

                continue;
            }

            try
            {
                CleanupExecutionItemResult result =
                    _deletionStrategy.Delete(
                        item,
                        cancellationToken
                    );

                results.Add(result);
            }
            catch (OperationCanceledException)
            {
                results.Add(CreateResult(
                    item,
                    CleanupExecutionStatus.Cancelled,
                    "La operación fue cancelada."
                ));
            }
            catch (Exception ex)
            {
                results.Add(CreateResult(
                    item,
                    CleanupExecutionStatus.Failed,
                    $"Error durante la ejecución: {ex.Message}"
                ));
            }
        }

        return new CleanupExecutionReport(results);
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