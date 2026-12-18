
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

using TempCleaner.Core.Models;
using TempCleaner.Core.Services;

namespace TempCleaner.App;

public partial class MainWindow : Window
{
    private readonly CleanupAnalysisService _analysisService;
    private readonly CleanupValidationService _validationService;
    private readonly CleanupPlanService _planService;
    private readonly CleanupExecutionService _executionService;
    private readonly DemoCleanupLocationProvider _demoLocationProvider;
    private readonly CleanupHistoryService _historyService;

    public MainWindow()
    {
        InitializeComponent();

        // MODO DEMOSTRACIÓN:
        // La aplicación solo podrá acceder a archivos de prueba.
        _demoLocationProvider = new DemoCleanupLocationProvider();

        ICleanupLocationProvider locationProvider =
            _demoLocationProvider;

        _analysisService = new CleanupAnalysisService(
            locationProvider,
            new TempScanner(),
            new CleanupClassifier()
        );

        _validationService = new CleanupValidationService(
            locationProvider,
            new CleanupValidator()
        );

        _planService = new CleanupPlanService(
            _validationService
        );

        var auditLog = new JsonLinesCleanupAuditLog();

        // El lector utilizará exactamente la misma carpeta
        // donde se guardan los registros de auditoría.
        string? auditDirectory =
            Path.GetDirectoryName(auditLog.LogFilePath);

        var auditReader = new JsonLinesCleanupAuditReader(
            auditDirectory
        );

        _historyService = new CleanupHistoryService(
            auditReader
        );

        _executionService = new CleanupExecutionService(
            new WindowsFileDeletionStrategy(locationProvider),
            auditLog
        );

        RefreshDrives();
        RefreshHistory();

        Closed += (_, _) => _demoLocationProvider.Dispose();
    }


    // HISTORIAL DE LIMPIEZAS

    private void RefreshHistoryButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        RefreshHistory();
    }

    private void RefreshHistory()
    {
        try
        {
            IReadOnlyList<CleanupHistoryEntry> history =
                _historyService.GetHistory();

            var rows = history
                .Select(entry => new HistoryEntryRow(
                    entry,
                    entry.StartedAtUtc
                        .ToLocalTime()
                        .ToString("g"),
                    entry.TotalFileCount.ToString("N0"),
                    entry.DeletedCount.ToString("N0"),
                    FormatBytes(entry.DeletedBytes),
                    entry.RejectedCount.ToString("N0"),
                    GetHistoryStatusLabel(entry)
                ))
                .ToList();

            HistoryListView.ItemsSource = rows;

            // ESTADÍSTICAS GENERALES
            HistoryOperationsCountText.Text =
                history.Count.ToString("N0");

            HistoryDeletedCountText.Text =
                history.Sum(entry => entry.DeletedCount).ToString("N0");

            HistoryDeletedSizeText.Text =
                FormatBytes(history.Sum(entry => entry.DeletedBytes));

            HistoryWarningCountText.Text =
                history.Count(entry =>
                    entry.HasWarnings ||
                    entry.NotConfirmedCount > 0
                ).ToString("N0");

            HistoryItemsListView.ItemsSource =
                Array.Empty<HistoryItemRow>();

            HistoryDetailsTitleText.Text =
                "Seleccioná una operación para consultar sus archivos.";

            HistoryStatusText.Text = history.Count == 0
                ? "Todavía no hay operaciones registradas."
                : $"Se cargaron {history.Count:N0} operaciones del historial.";

            // Seleccionar automáticamente la operación más reciente.
            if (rows.Count > 0)
            {
                HistoryListView.SelectedIndex = 0;
            }
        }
        catch (Exception ex)
        {
            HistoryListView.ItemsSource =
                Array.Empty<HistoryEntryRow>();

            HistoryItemsListView.ItemsSource =
                Array.Empty<HistoryItemRow>();

            HistoryOperationsCountText.Text = "—";
            HistoryDeletedCountText.Text = "—";
            HistoryDeletedSizeText.Text = "—";
            HistoryWarningCountText.Text = "—";

            HistoryStatusText.Text =
                $"No se pudo cargar el historial: {ex.Message}";

            HistoryDetailsTitleText.Text =
                "No hay detalles disponibles.";
        }
    }

    private void HistoryListView_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (HistoryListView.SelectedItem is not HistoryEntryRow selected)
        {
            return;
        }

        CleanupHistoryEntry entry = selected.Entry;

        HistoryDetailsTitleText.Text =
            $"Archivos de la operación: {entry.StartedAtUtc.ToLocalTime():g}";

        var details = entry.Items
            .Select(item => new HistoryItemRow(
                item.FileName,
                GetHistoryItemStatusLabel(item),
                FormatBytes(item.SizeBytes),
                item.TimestampUtc.ToLocalTime().ToString("g"),
                item.Message,
                item.FullPath
            ))
            .ToList();

        HistoryItemsListView.ItemsSource = details;
    }

    private static string GetHistoryStatusLabel(
        CleanupHistoryEntry entry)
    {
        if (entry.IncompleteCount > 0)
            return "Incompleta";

        if (entry.FailedCount > 0)
            return "Con errores";

        if (entry.RejectedCount > 0 ||
            entry.CancelledCount > 0 ||
            entry.NotConfirmedCount > 0)
        {
            return "Con advertencias";
        }

        if (entry.DeletedCount > 0)
            return "Completada";

        return "Sin eliminaciones";
    }

    private static string GetHistoryItemStatusLabel(
        CleanupHistoryItem item)
    {
        if (item.IsIncomplete)
            return "Incompleto";

        return item.Status switch
        {
            CleanupExecutionStatus.Deleted => "Eliminado",
            CleanupExecutionStatus.Rejected => "Rechazado",
            CleanupExecutionStatus.Failed => "Error",
            CleanupExecutionStatus.NotConfirmed => "No confirmado",
            CleanupExecutionStatus.Cancelled => "Cancelado",
            _ => "Desconocido"
        };
    }


    // DETECTAR UNIDADES
    private void RefreshDrives()
    {
        var drives = new List<DriveRow>();

        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            try
            {
                if (!drive.IsReady)
                    continue;

                drives.Add(new DriveRow(
                    drive.Name,
                    drive.DriveType.ToString(),
                    FormatBytes(drive.AvailableFreeSpace),
                    FormatBytes(drive.TotalSize)
                ));
            }
            catch (IOException)
            {
                // Unidad no disponible.
            }
            catch (UnauthorizedAccessException)
            {
                // Sin permisos.
            }
            catch (System.Security.SecurityException)
            {
                // Unidad protegida.
            }
        }

        DrivesListView.ItemsSource = drives;
    }

    // ANALIZAR ARCHIVOS

    private async void AnalyzeButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        SetBusy(true);

        try
        {
            await AnalyzeFilesAsync();
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task<bool> AnalyzeFilesAsync()
    {
        AnalyzeButton.Content = "Analizando...";

        FilesListView.ItemsSource = null;

        FilesCountText.Text = "—";
        TotalSizeText.Text = "—";
        IssuesCountText.Text = "—";

        PotentialCandidateCountText.Text = "—";
        PotentialCandidateSizeText.Text = "—";

        ReviewRequiredCountText.Text = "—";
        ReviewRequiredSizeText.Text = "—";

        ProtectedCountText.Text = "—";
        ProtectedSizeText.Text = "—";

        SelectionStatusText.Text =
            "Selección: 0 archivos · 0 B";

        ValidationStatusText.Text =
            "Todavía no se validaron archivos.";

        PlanStatusText.Text =
            "Todavía no se realizó una simulación.";

        ScanStatusText.Text =
            "Analizando las ubicaciones temporales...";

        try
        {
            CleanupAnalysisReport result =
                await _analysisService.AnalyzeAsync();

            // Actualizar las unidades de almacenamiento.
            RefreshDrives();

            // RESUMEN GENERAL
            FilesCountText.Text =
                result.TotalFiles.ToString("N0");

            TotalSizeText.Text =
                FormatBytes(result.TotalSizeBytes);

            IssuesCountText.Text =
                result.IssueCount.ToString("N0");

            // CANDIDATOS
            PotentialCandidateCountText.Text =
                result.PotentialCandidateCount.ToString("N0");

            PotentialCandidateSizeText.Text =
                FormatBytes(result.PotentialCandidateSizeBytes);

            // REVISION
            ReviewRequiredCountText.Text =
                result.ReviewRequiredCount.ToString("N0");

            ReviewRequiredSizeText.Text =
                FormatBytes(result.ReviewRequiredSizeBytes);

            // PROTEGIDOS
            ProtectedCountText.Text =
                result.ProtectedCount.ToString("N0");

            ProtectedSizeText.Text =
                FormatBytes(result.ProtectedSizeBytes);

            // TABLA
            var rows = result.ClassifiedFiles
                .OrderByDescending(item => item.File.SizeBytes)
                .Take(250)
                .Select(item => new FileRow(
                    item,
                    item.File.Name,
                    GetCategoryLabel(item.Category),
                    item.Reason,
                    "Sin validar",
                    "Todavía no se realizaron comprobaciones.",
                    item.File.LocationName,
                    item.File.FullPath,
                    item.File.SizeBytes,
                    FormatBytes(item.File.SizeBytes),
                    item.File.LastModifiedUtc.ToLocalTime().ToString("g")
                ))
                .ToList();

            FilesListView.ItemsSource = rows;

            ScanStatusText.Text =
                $"Análisis completado. Se encontraron " +
                $"{result.TotalFiles:N0} archivos. " +
                $"Se muestran hasta 250 resultados.";

            if (result.IssueCount > 0)
            {
                ScanStatusText.Text +=
                    $" Se registraron {result.IssueCount:N0} incidencias.";
            }

            UpdateSelectionSummary();

            return true;
        }
        catch (Exception ex)
        {
            ScanStatusText.Text =
                "No se pudo completar el análisis.";

            MessageBox.Show(
                $"Error durante el análisis:\n\n{ex.Message}",
                "TempCleaner",
                MessageBoxButton.OK,
                MessageBoxImage.Error
            );

            return false;
        }
    }

    // VALIDAR SELECCION
    private async void ValidateSelectedButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        var selectedRows = GetSelectedRows();

        if (selectedRows.Count == 0)
        {
            ShowNoSelectionMessage();
            return;
        }

        SetBusy(true);

        ValidationStatusText.Text =
            $"Validando {selectedRows.Count:N0} archivos...";

        try
        {
            IReadOnlyList<ValidatedFile> results =
                await _validationService.ValidateAsync(
                    selectedRows.Select(row => row.ClassifiedFile)
                );

            ApplyValidationResults(
                results,
                selectedRows.Select(row => row.FullPath)
            );

            int approvedCount = results.Count(
                item => item.ValidationResult.IsEligibleForConfirmation
            );

            int rejectedCount = results.Count - approvedCount;

            ValidationStatusText.Text =
                $"Validación terminada: {approvedCount:N0} superaron " +
                $"las comprobaciones y {rejectedCount:N0} fueron rechazados.";

            ValidationStatusText.Text +=
                " Esto no autoriza la eliminación.";
        }
        catch (Exception ex)
        {
            ValidationStatusText.Text =
                "No se pudo completar la validación.";

            MessageBox.Show(
                $"Error durante la validación:\n\n{ex.Message}",
                "TempCleaner",
                MessageBoxButton.OK,
                MessageBoxImage.Error
            );
        }
        finally
        {
            SetBusy(false);
        }
    }

    // SIMULAR LIMPIEZA
    private async void SimulateCleanupButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        var selectedRows = GetSelectedRows();

        if (selectedRows.Count == 0)
        {
            ShowNoSelectionMessage();
            return;
        }

        SetBusy(true);

        PlanStatusText.Text =
            $"Preparando simulación para {selectedRows.Count:N0} archivos...";

        try
        {
            CleanupPlan plan =
                await _planService.CreateDryRunAsync(
                    selectedRows.Select(row => row.ClassifiedFile)
                );

            // Actualizar las filas con las validaciones realizadas
            // durante la creación del plan.
            ApplyValidationResults(
                plan.Items,
                selectedRows.Select(row => row.FullPath)
            );

            ValidationStatusText.Text =
                $"Validación de simulación: " +
                $"{plan.EligibleCount:N0} aprobados y " +
                $"{plan.RejectedCount:N0} rechazados.";

            string estimatedSize =
                FormatBytes(plan.EstimatedBytes);

            PlanStatusText.Text =
                $"Simulación completada: {plan.EligibleCount:N0} " +
                $"aprobados, {plan.RejectedCount:N0} rechazados. " +
                $"Espacio estimado: {estimatedSize}.";

            string summary =
                "SIMULACIÓN DE LIMPIEZA\n\n" +
                $"Archivos seleccionados: {plan.SelectedCount:N0}\n" +
                $"Archivos aprobados: {plan.EligibleCount:N0}\n" +
                $"Archivos rechazados: {plan.RejectedCount:N0}\n\n" +
                $"Espacio estimado: {estimatedSize}\n\n" +
                "Esta operación fue solamente una simulación.\n" +
                "No se eliminó ningún archivo.";

            MessageBox.Show(
                summary,
                "TempCleaner - Dry Run",
                MessageBoxButton.OK,
                MessageBoxImage.Information
            );
        }
        catch (Exception ex)
        {
            PlanStatusText.Text =
                "No se pudo completar la simulación.";

            MessageBox.Show(
                $"Error durante la simulación:\n\n{ex.Message}",
                "TempCleaner",
                MessageBoxButton.OK,
                MessageBoxImage.Error
            );
        }
        finally
        {
            SetBusy(false);
        }
    }


    private async void CleanSelectedButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        var selectedRows = GetSelectedRows();

        if (selectedRows.Count == 0)
        {
            ShowNoSelectionMessage();
            return;
        }

        SetBusy(true);

        try
        {
            PlanStatusText.Text =
                "Revalidando archivos antes de preparar la limpieza...";

            // Crear un plan nuevo. No reutilizar validaciones antiguas.
            CleanupPlan plan =
                await _planService.CreateDryRunAsync(
                    selectedRows.Select(row => row.ClassifiedFile)
                );

            ApplyValidationResults(
                plan.Items,
                selectedRows.Select(row => row.FullPath)
            );

            if (plan.EligibleCount == 0)
            {
                PlanStatusText.Text =
                    "No hay archivos que hayan superado las validaciones.";

                MessageBox.Show(
                    "Ningún archivo seleccionado está autorizado para continuar.",
                    "TempCleaner",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );

                return;
            }

            string estimatedSize = FormatBytes(plan.EstimatedBytes);

            string confirmationMessage =
                "VAS A ELIMINAR ARCHIVOS DE DEMOSTRACIÓN\n\n" +
                $"Archivos seleccionados: {plan.SelectedCount:N0}\n" +
                $"Archivos candidatos aprobados: {plan.EligibleCount:N0}\n" +
                $"Archivos rechazados: {plan.RejectedCount:N0}\n\n" +
                $"Tamaño estimado de los archivos: {estimatedSize}\n\n" +
                "Se eliminarán únicamente archivos ficticios creados por TempCleaner.\n" +
                "No se eliminarán archivos personales ni temporales reales de Windows.\n\n" +
                "Esta eliminación es real y no se puede deshacer.\n\n" +
                "¿Confirmás que querés continuar?";

            MessageBoxResult confirmation = MessageBox.Show(
                confirmationMessage,
                "Confirmar eliminación de demostración",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning
            );


            if (confirmation != MessageBoxResult.Yes)
            {
                PlanStatusText.Text =
                    "Limpieza cancelada. No se intentó eliminar ningún archivo.";

                return;
            }

            PlanStatusText.Text =
                "Ejecutando limpieza y registrando las operaciones...";

            CleanupExecutionReport report =
                await _executionService.ExecuteAsync(
                    plan,
                    userConfirmed: true
                );

            // Actualizar el historial después de registrar la operación.
            RefreshHistory();

            ApplyExecutionResults(
                report,
                selectedRows.Select(row => row.FullPath)
            );

            PlanStatusText.Text =
                $"Operación terminada: {report.DeletedCount} eliminados, " +
                $"{report.RejectedCount} rechazados y " +
                $"{report.FailedCount} errores.";

            string reportMessage =
                "INFORME DE LIMPIEZA\n\n" +
                $"Marcados para eliminación: {report.DeletedCount:N0}\n" +
                $"Rechazados: {report.RejectedCount:N0}\n" +
                $"Errores: {report.FailedCount:N0}\n" +
                $"Cancelados: {report.CancelledCount:N0}\n\n" +
                $"Tamaño de archivos marcados: {FormatBytes(report.DeletedBytes)}\n\n" +
                "El espacio recuperado real puede diferir del tamaño estimado.";

            MessageBox.Show(
                reportMessage,
                "TempCleaner - Informe de limpieza",
                MessageBoxButton.OK,
                report.FailedCount > 0
                    ? MessageBoxImage.Warning
                    : MessageBoxImage.Information
            );

            FilesListView.UnselectAll();

            // Actualizar automáticamente la información después de limpiar.
            bool analysisRefreshed = await AnalyzeFilesAsync();

            if (analysisRefreshed)
            {
                PlanStatusText.Text =
                    $"Limpieza completada: {report.DeletedCount:N0} eliminados. " +
                    "La lista y el espacio disponible se actualizaron.";
            }
            else
            {
                PlanStatusText.Text =
                    "La limpieza terminó, pero no se pudo actualizar " +
                    "el análisis. Volvé a intentar analizar temporales.";
            }

        }
        catch (Exception ex)
        {
            PlanStatusText.Text =
                "No se pudo completar la limpieza.";

            MessageBox.Show(
                $"Error durante la limpieza:\n\n{ex.Message}",
                "TempCleaner",
                MessageBoxButton.OK,
                MessageBoxImage.Error
            );
        }
        finally
        {
            SetBusy(false);
        }
    }


    // APLICAR RESULTADOS DE VALIDACION A LA TABLA
    private void ApplyValidationResults(
        IEnumerable<ValidatedFile> validationResults,
        IEnumerable<string> selectedPaths)
    {
        var validationByPath = validationResults.ToDictionary(
            item => item.ClassifiedFile.File.FullPath,
            StringComparer.OrdinalIgnoreCase
        );

        var selectedPathSet = selectedPaths.ToHashSet(
            StringComparer.OrdinalIgnoreCase
        );

        var updatedRows = FilesListView.Items
            .Cast<FileRow>()
            .Select(row =>
            {
                if (!validationByPath.TryGetValue(
                    row.FullPath,
                    out ValidatedFile? validated))
                {
                    return row;
                }

                bool eligible =
                    validated.ValidationResult.IsEligibleForConfirmation;

                return row with
                {
                    ValidationStatus = eligible
                        ? "Aprobó comprobaciones"
                        : "Rechazado",

                    ValidationReason =
                        validated.ValidationResult.Reason
                };
            })
            .ToList();

        FilesListView.ItemsSource = updatedRows;

        // Restaurar la selección.
        foreach (FileRow row in FilesListView.Items)
        {
            if (selectedPathSet.Contains(row.FullPath))
            {
                FilesListView.SelectedItems.Add(row);
            }
        }

        UpdateSelectionSummary();
    }


    private void ApplyExecutionResults(
        CleanupExecutionReport report,
        IEnumerable<string> selectedPaths)
    {
        var resultsByPath = report.Items.ToDictionary(
            item => item.FullPath,
            StringComparer.OrdinalIgnoreCase
        );

        var selectedPathSet = selectedPaths.ToHashSet(
            StringComparer.OrdinalIgnoreCase
        );

        var updatedRows = FilesListView.Items
            .Cast<FileRow>()
            .Select(row =>
            {
                if (!resultsByPath.TryGetValue(
                    row.FullPath,
                    out CleanupExecutionItemResult? result))
                {
                    return row;
                }

                string status = result.Status switch
                {
                    CleanupExecutionStatus.Deleted => "Marcado para eliminación",
                    CleanupExecutionStatus.Rejected => "Rechazado",
                    CleanupExecutionStatus.Failed => "Error",
                    CleanupExecutionStatus.NotConfirmed => "No confirmado",
                    CleanupExecutionStatus.Cancelled => "Cancelado",
                    _ => "Desconocido"
                };

                return row with
                {
                    ValidationStatus = status,
                    ValidationReason = result.Message
                };
            })
            .ToList();

        FilesListView.ItemsSource = updatedRows;

        foreach (FileRow row in FilesListView.Items)
        {
            if (selectedPathSet.Contains(row.FullPath))
            {
                FilesListView.SelectedItems.Add(row);
            }
        }

        UpdateSelectionSummary();
    }


    // OBTENER FILAS SELECCIONADAS
    private List<FileRow> GetSelectedRows()
    {
        return FilesListView.SelectedItems
            .Cast<FileRow>()
            .ToList();
    }

    // CONTROLAR BOTONES
    private void SetBusy(bool isBusy)
    {
        AnalyzeButton.IsEnabled = !isBusy;
        ValidateSelectedButton.IsEnabled = false;
        SimulateCleanupButton.IsEnabled = false;
        CleanSelectedButton.IsEnabled = false;
        RefreshHistoryButton.IsEnabled = !isBusy;

        if (isBusy)
        {
            AnalyzeButton.Content = "Procesando...";
        }
        else
        {
            AnalyzeButton.Content = "Analizar temporales";
            UpdateActionButtons();
        }
    }

    private void UpdateActionButtons()
    {
        bool hasSelection =
            FilesListView.SelectedItems.Count > 0;

        bool hasPotentialCandidate = FilesListView.SelectedItems
            .Cast<FileRow>()
            .Any(row =>
                row.ClassifiedFile.Category ==
                CleanupCategory.PotentialCandidate
            );

        ValidateSelectedButton.IsEnabled = hasSelection;
        SimulateCleanupButton.IsEnabled = hasSelection;
        CleanSelectedButton.IsEnabled = hasPotentialCandidate;
    }

    // CAMBIO DE SELECCION
    private void FilesListView_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        UpdateSelectionSummary();
        UpdateActionButtons();
    }

    // RESUMEN DE SELECCION
    private void UpdateSelectionSummary()
    {
        var selectedFiles = GetSelectedRows();

        long selectedSize = selectedFiles.Sum(
            file => file.SizeBytes
        );

        SelectionStatusText.Text =
            $"Selección: {selectedFiles.Count:N0} archivos · " +
            $"{FormatBytes(selectedSize)}";
    }

    private void ShowNoSelectionMessage()
    {
        MessageBox.Show(
            "Seleccioná al menos un archivo para continuar.",
            "TempCleaner",
            MessageBoxButton.OK,
            MessageBoxImage.Information
        );
    }

    // TRADUCIR CATEGORIAS
    private static string GetCategoryLabel(
        CleanupCategory category)
    {
        return category switch
        {
            CleanupCategory.PotentialCandidate =>
                "Candidato potencial",

            CleanupCategory.ReviewRequired =>
                "Requiere revisión",

            CleanupCategory.Protected =>
                "Protegido",

            _ => "Desconocido"
        };
    }

    // FORMATEAR TAMAÑOS
    private static string FormatBytes(long bytes)
    {
        string[] sizes = { "B", "KB", "MB", "GB", "TB" };

        double size = bytes;
        int order = 0;

        while (size >= 1024 && order < sizes.Length - 1)
        {
            order++;
            size /= 1024;
        }

        return $"{size:0.##} {sizes[order]}";
    }

    // MODELO DE UNIDADES
    private sealed record DriveRow(
        string Name,
        string Type,
        string Free,
        string Total
    );

    // MODELO DE ARCHIVOS
    private sealed record FileRow(
        ClassifiedFile ClassifiedFile,
        string Name,
        string Category,
        string Reason,
        string ValidationStatus,
        string ValidationReason,
        string Location,
        string FullPath,
        long SizeBytes,
        string Size,
        string Modified
    );

    // MODELOS VISUALES DEL HISTORIAL

    private sealed record HistoryEntryRow(
        CleanupHistoryEntry Entry,
        string StartedAt,
        string TotalFiles,
        string DeletedFiles,
        string DeletedSize,
        string RejectedFiles,
        string Status
    );

    private sealed record HistoryItemRow(
        string FileName,
        string Status,
        string Size,
        string Timestamp,
        string Message,
        string FullPath
    );
}
