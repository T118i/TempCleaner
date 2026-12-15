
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

    public MainWindow()
    {
        InitializeComponent();

        var locationProvider = new CleanupLocationProvider();

        _analysisService = new CleanupAnalysisService(
            locationProvider,
            new TempScanner(),
            new CleanupClassifier()
        );

        _validationService = new CleanupValidationService(
            locationProvider,
            new CleanupValidator()
        );

        RefreshDrives();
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
        AnalyzeButton.IsEnabled = false;
        ValidateSelectedButton.IsEnabled = false;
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
            "Los resultados todavía no fueron validados.";

        ScanStatusText.Text =
            "Analizando las ubicaciones temporales...";

        try
        {
            CleanupAnalysisReport result =
                await _analysisService.AnalyzeAsync();

            FilesCountText.Text =
                result.TotalFiles.ToString("N0");

            TotalSizeText.Text =
                FormatBytes(result.TotalSizeBytes);

            IssuesCountText.Text =
                result.IssueCount.ToString("N0");

            PotentialCandidateCountText.Text =
                result.PotentialCandidateCount.ToString("N0");

            PotentialCandidateSizeText.Text =
                FormatBytes(result.PotentialCandidateSizeBytes);

            ReviewRequiredCountText.Text =
                result.ReviewRequiredCount.ToString("N0");

            ReviewRequiredSizeText.Text =
                FormatBytes(result.ReviewRequiredSizeBytes);

            ProtectedCountText.Text =
                result.ProtectedCount.ToString("N0");

            ProtectedSizeText.Text =
                FormatBytes(result.ProtectedSizeBytes);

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
        }
        finally
        {
            AnalyzeButton.IsEnabled = true;
            AnalyzeButton.Content = "Analizar temporales";
        }
    }

    // VALIDAR ARCHIVOS SELECCIONADOS
    private async void ValidateSelectedButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        var selectedRows = FilesListView.SelectedItems
            .Cast<FileRow>()
            .ToList();

        if (selectedRows.Count == 0)
        {
            MessageBox.Show(
                "Seleccioná al menos un archivo para validar.",
                "TempCleaner",
                MessageBoxButton.OK,
                MessageBoxImage.Information
            );

            return;
        }

        AnalyzeButton.IsEnabled = false;
        ValidateSelectedButton.IsEnabled = false;

        ValidationStatusText.Text =
            $"Validando {selectedRows.Count:N0} archivos...";

        try
        {
            IReadOnlyList<ValidatedFile> results =
                await _validationService.ValidateAsync(
                    selectedRows.Select(row => row.ClassifiedFile)
                );

            var validationByPath = results.ToDictionary(
                item => item.ClassifiedFile.File.FullPath,
                StringComparer.OrdinalIgnoreCase
            );

            var selectedPaths = selectedRows
                .Select(row => row.FullPath)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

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

            // Restaurar la selección anterior.
            foreach (FileRow row in FilesListView.Items)
            {
                if (selectedPaths.Contains(row.FullPath))
                {
                    FilesListView.SelectedItems.Add(row);
                }
            }

            int approvedCount = results.Count(
                item => item.ValidationResult.IsEligibleForConfirmation
            );

            int rejectedCount = results.Count - approvedCount;

            ValidationStatusText.Text =
                $"Validación terminada: {approvedCount:N0} superaron " +
                $"las comprobaciones y {rejectedCount:N0} fueron rechazados.";

            ValidationStatusText.Text +=
                " Esto no autoriza todavía la eliminación.";

            UpdateSelectionSummary();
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
            AnalyzeButton.IsEnabled = true;

            ValidateSelectedButton.IsEnabled =
                FilesListView.SelectedItems.Count > 0;
        }
    }

    // CAMBIO DE SELECCION
    private void FilesListView_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        UpdateSelectionSummary();

        ValidateSelectedButton.IsEnabled =
            FilesListView.SelectedItems.Count > 0;
    }

    // RESUMEN DE SELECCION
    private void UpdateSelectionSummary()
    {
        var selectedFiles = FilesListView.SelectedItems
            .Cast<FileRow>()
            .ToList();

        long selectedSize = selectedFiles.Sum(
            file => file.SizeBytes
        );

        SelectionStatusText.Text =
            $"Selección: {selectedFiles.Count:N0} archivos · " +
            $"{FormatBytes(selectedSize)}";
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
}
