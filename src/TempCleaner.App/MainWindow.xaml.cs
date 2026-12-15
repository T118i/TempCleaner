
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

    public MainWindow()
    {
        InitializeComponent();

        _analysisService = new CleanupAnalysisService(
            new CleanupLocationProvider(),
            new TempScanner(),
            new CleanupClassifier()
        );

        RefreshDrives();
    }

    // DETECTAR UNIDADES DE ALMACENAMIENTO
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
                // Se omiten las unidades que no pueden consultarse.
            }
            catch (UnauthorizedAccessException)
            {
                // Se omiten las unidades sin permisos.
            }
            catch (System.Security.SecurityException)
            {
                // Se omiten las unidades protegidas.
            }
        }

        DrivesListView.ItemsSource = drives;
    }

    // EJECUTAR ANALISIS
    private async void AnalyzeButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        AnalyzeButton.IsEnabled = false;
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
            "Selección: 0 archivos · 0 B (solo revisión)";

        ScanStatusText.Text =
            "Analizando las ubicaciones temporales...";

        try
        {
            CleanupAnalysisReport result =
                await _analysisService.AnalyzeAsync();

            // RESUMEN GENERAL
            FilesCountText.Text =
                result.TotalFiles.ToString("N0");

            TotalSizeText.Text =
                FormatBytes(result.TotalSizeBytes);

            IssuesCountText.Text =
                result.IssueCount.ToString("N0");

            // CANDIDATOS POTENCIALES
            PotentialCandidateCountText.Text =
                result.PotentialCandidateCount.ToString("N0");

            PotentialCandidateSizeText.Text =
                FormatBytes(result.PotentialCandidateSizeBytes);

            // REQUIEREN REVISION
            ReviewRequiredCountText.Text =
                result.ReviewRequiredCount.ToString("N0");

            ReviewRequiredSizeText.Text =
                FormatBytes(result.ReviewRequiredSizeBytes);

            // ARCHIVOS PROTEGIDOS
            ProtectedCountText.Text =
                result.ProtectedCount.ToString("N0");

            ProtectedSizeText.Text =
                FormatBytes(result.ProtectedSizeBytes);

            // CONSTRUIR TABLA DE ARCHIVOS
            var rows = result.ClassifiedFiles
                .OrderByDescending(item => item.File.SizeBytes)
                .Take(250)
                .Select(item => new FileRow(
                    item.File.Name,
                    GetCategoryLabel(item.Category),
                    item.Reason,
                    item.File.LocationName,
                    item.File.FullPath,
                    item.File.SizeBytes,
                    FormatBytes(item.File.SizeBytes),
                    item.File.LastModifiedUtc
                        .ToLocalTime()
                        .ToString("g")
                ))
                .ToList();

            FilesListView.ItemsSource = rows;

            // ESTADO FINAL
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
                $"Ocurrió un error durante el análisis:\n\n{ex.Message}",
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

    // ACTUALIZAR SELECCION DE ARCHIVOS
    private void FilesListView_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        UpdateSelectionSummary();
    }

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
            $"{FormatBytes(selectedSize)} (solo revisión)";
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
        string Name,
        string Category,
        string Reason,
        string Location,
        string FullPath,
        long SizeBytes,
        string Size,
        string Modified
    );
}
