using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using TempCleaner.Core.Models;
using TempCleaner.Core.Services;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace TempCleaner.App;

public partial class MainWindow : Window
{
    private readonly CleanupAnalysisService _analysisService;
    private readonly CleanupValidationService _validationService;
    private readonly CleanupPlanService _planService;
    private readonly CleanupExecutionService _executionService;
    private readonly DemoCleanupLocationProvider _demoLocationProvider;
    private readonly CleanupHistoryService _historyService;
    private readonly DriveStorageCaptureService _driveStorageCaptureService;
    private readonly DriveStorageHistoryService _driveStorageHistoryService;
    private readonly DriveStorageAlertService _driveStorageAlertService;
    private readonly DriveStorageTrendService _driveStorageTrendService;
    private readonly DispatcherTimer _driveStorageTimer;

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
            System.IO.Path.GetDirectoryName(auditLog.LogFilePath);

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

        // Captura y persistencia del estado real de las unidades.
        // Este servicio solo consulta el almacenamiento; no modifica archivos.
        var driveStorageLog = new JsonLinesDriveStorageLog();

        _driveStorageCaptureService = new DriveStorageCaptureService(
            new SystemDriveStorageProvider(),
            driveStorageLog
        );

        _driveStorageHistoryService = new DriveStorageHistoryService(
            driveStorageLog
        );

        _driveStorageAlertService = new DriveStorageAlertService();
        _driveStorageTrendService = new DriveStorageTrendService();

        // El temporizador se ejecuta en el hilo de la interfaz WPF.
        _driveStorageTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMinutes(15)
        };
        _driveStorageTimer.Tick += DriveStorageTimer_Tick;

        RefreshDrives();
        CaptureDriveStorageSnapshots();
        RefreshStorageHistoryChart();
        RefreshDriveStorageAlerts();
        RefreshHistory();

        Closed += (_, _) =>
        {
            _driveStorageTimer.Stop();
            _driveStorageTimer.Tick -= DriveStorageTimer_Tick;
            _demoLocationProvider.Dispose();
        };

        // Primera captura realizada; iniciar las capturas periódicas.
        _driveStorageTimer.Start();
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

                long totalBytes = drive.TotalSize;
                long freeBytes = drive.TotalFreeSpace;

                if (totalBytes <= 0)
                    continue;

                long usedBytes = Math.Clamp(
                    totalBytes - freeBytes,
                    0,
                    totalBytes
                );

                double usagePercent =
                    usedBytes * 100d / totalBytes;

                drives.Add(new DriveRow(
                    drive.Name,
                    drive.DriveType.ToString(),
                    FormatBytes(usedBytes),
                    FormatBytes(freeBytes),
                    FormatBytes(totalBytes),
                    usagePercent,
                    $"{usagePercent:0.0}%",
                    GetDriveUsageBrush(usagePercent)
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

    // HISTORIAL DE ALMACENAMIENTO

    private void DriveStorageTimer_Tick(object? sender, EventArgs e)
    {
        CaptureDriveStorageSnapshots();
        RefreshDrives();
        RefreshStorageHistoryChart();
        RefreshDriveStorageAlerts();
    }

    private void CaptureDriveStorageSnapshots()
    {
        try
        {
            IReadOnlyList<DriveStorageSnapshot> snapshots =
                _driveStorageCaptureService.CaptureAndSave();

            Debug.WriteLine(
                $"TempCleaner: se guardaron {snapshots.Count} " +
                "mediciones de almacenamiento."
            );
        }
        catch (Exception ex)
        {
            // Un fallo al guardar el historial no debe cerrar ni bloquear la app.
            // Se deja constancia en la salida de depuración para poder diagnosticarlo.
            Debug.WriteLine(
                $"TempCleaner: no se pudo guardar el historial de almacenamiento: {ex}"
            );
        }
    }


    private void RefreshDriveStorageAlerts()
    {
        try
        {
            IReadOnlyList<DriveStorageSnapshot> latestSnapshots =
                _driveStorageHistoryService.GetLatestSnapshots();

            if (latestSnapshots.Count == 0)
            {
                StorageAlertsSummaryText.Text =
                    "Todavía no hay mediciones disponibles para evaluar las unidades.";
                StorageAlertsSummaryText.Foreground = Brushes.SlateGray;
                StorageAlertsItemsControl.ItemsSource =
                    Array.Empty<DriveStorageAlertRow>();
                StorageAlertsItemsControl.Visibility = Visibility.Collapsed;
                return;
            }

            IReadOnlyList<DriveStorageAlert> alerts =
                _driveStorageAlertService.Evaluate(latestSnapshots);

            if (alerts.Count == 0)
            {
                StorageAlertsSummaryText.Text =
                    $"Sin alertas. Las {latestSnapshots.Count:N0} unidades " +
                    "están por debajo del umbral de advertencia (75 %).";
                StorageAlertsSummaryText.Foreground = Brushes.ForestGreen;
                StorageAlertsItemsControl.ItemsSource =
                    Array.Empty<DriveStorageAlertRow>();
                StorageAlertsItemsControl.Visibility = Visibility.Collapsed;
                return;
            }

            int criticalCount = alerts.Count(
                alert => alert.Level == DriveStorageAlertLevel.Critical);
            int warningCount = alerts.Count(
                alert => alert.Level == DriveStorageAlertLevel.Warning);

            StorageAlertsSummaryText.Text = criticalCount > 0
                ? $"Se detectaron {criticalCount:N0} alertas críticas y " +
                  $"{warningCount:N0} advertencias. Revisá las unidades indicadas."
                : $"Se detectaron {warningCount:N0} unidades en estado de advertencia.";

            StorageAlertsSummaryText.Foreground = criticalCount > 0
                ? Brushes.Firebrick
                : Brushes.DarkOrange;

            var rows = alerts.Select(alert =>
            {
                bool isCritical =
                    alert.Level == DriveStorageAlertLevel.Critical;

                return new DriveStorageAlertRow(
                    alert.DriveName,
                    isCritical ? "ESTADO CRÍTICO" : "ADVERTENCIA",
                    $"{alert.UsagePercent:0.0}% ocupado",
                    alert.Message,
                    isCritical ? Brushes.Firebrick : Brushes.DarkOrange,
                    isCritical ? Brushes.MistyRose : Brushes.LemonChiffon,
                    isCritical ? Brushes.IndianRed : Brushes.Goldenrod
                );
            }).ToList();

            StorageAlertsItemsControl.ItemsSource = rows;
            StorageAlertsItemsControl.Visibility = Visibility.Visible;
        }
        catch (Exception ex)
        {
            StorageAlertsSummaryText.Text =
                "No se pudo evaluar el estado de las unidades. " +
                "Consultá la salida de depuración para más detalles.";
            StorageAlertsSummaryText.Foreground = Brushes.Firebrick;
            StorageAlertsItemsControl.ItemsSource =
                Array.Empty<DriveStorageAlertRow>();
            StorageAlertsItemsControl.Visibility = Visibility.Collapsed;

            Debug.WriteLine(
                $"TempCleaner: no se pudieron actualizar las alertas de almacenamiento: {ex}"
            );
        }
    }


    // GRAFICO HISTORICO DE ALMACENAMIENTO

    private void StorageDriveComboBox_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        RenderStorageChart();
    }

    private void StorageChartModeComboBox_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (IsLoaded)
            RenderStorageChart();
    }

    private void StorageRangeComboBox_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (IsLoaded)
            RenderStorageChart();
    }

    private void StorageChartCanvas_SizeChanged(
        object sender,
        SizeChangedEventArgs e)
    {
        RenderStorageChart();
    }

    private void RefreshStorageHistoryChart()
    {
        try
        {
            IReadOnlyList<DriveStorageSnapshot> latestSnapshots =
                _driveStorageHistoryService.GetLatestSnapshots();

            List<string> driveNames = latestSnapshots
                .Select(snapshot => snapshot.DriveName)
                .ToList();

            string? previouslySelectedDrive =
                StorageDriveComboBox.SelectedItem as string;

            StorageDriveComboBox.ItemsSource = driveNames;

            if (previouslySelectedDrive is not null &&
                driveNames.Contains(
                    previouslySelectedDrive,
                    StringComparer.OrdinalIgnoreCase))
            {
                StorageDriveComboBox.SelectedItem = driveNames.First(
                    name => string.Equals(
                        name,
                        previouslySelectedDrive,
                        StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                StorageDriveComboBox.SelectedItem = driveNames.FirstOrDefault(
                    name => string.Equals(
                        name,
                        "C:\\",
                        StringComparison.OrdinalIgnoreCase))
                    ?? driveNames.FirstOrDefault();
            }

            if (driveNames.Count == 0)
            {
                StorageChartStatusText.Text =
                    "Todavía no hay mediciones de almacenamiento.";

                DrawEmptyStorageChart(
                    "El historial aparecerá después de la primera captura.");
                return;
            }

            RenderStorageChart();
        }
        catch (Exception ex)
        {
            StorageChartStatusText.Text =
                $"No se pudo cargar el historial de almacenamiento: {ex.Message}";

            DrawEmptyStorageChart(
                "No fue posible leer las mediciones guardadas.");
        }
    }

    private void RenderStorageChart()
    {
        if (StorageChartCanvas is null || StorageChartStatusText is null)
            return;

        if (StorageDriveComboBox.SelectedItem is not string selectedDrive)
        {
            StorageTrendSummaryText.Text = "Seleccioná una unidad.";
            StorageTrendSummaryText.Foreground = Brushes.SlateGray;
            StorageTrendDetailText.Text =
                "La tendencia aparecerá cuando haya una unidad seleccionada.";
            DrawEmptyStorageChart(
                "Seleccioná una unidad para consultar su historial.");
            return;
        }

        try
        {
            (DateTime fromUtc, DateTime toUtc, string periodLabel, bool allHistory) =
                GetSelectedStoragePeriod();

            IReadOnlyList<DriveStorageSnapshot> snapshots = allHistory
                ? _driveStorageHistoryService.GetHistoryForDrive(selectedDrive)
                : _driveStorageHistoryService.GetHistoryForDrive(
                    selectedDrive,
                    fromUtc,
                    toUtc);

            if (snapshots.Count == 0)
            {
                StorageChartStatusText.Text =
                    $"{selectedDrive} · No hay mediciones en {periodLabel}.";

                UpdateStorageTrendSummary(Array.Empty<DriveStorageSnapshot>(), periodLabel);
                DrawEmptyStorageChart(
                    "No hay datos para la unidad y el período seleccionados.");
                return;
            }

            DriveStorageSnapshot latest = snapshots[^1];

            StorageChartStatusText.Text =
                $"{selectedDrive} · {snapshots.Count:N0} mediciones · {periodLabel} · " +
                $"Última captura: {latest.CapturedAtUtc.ToLocalTime():dd/MM/yyyy HH:mm} · " +
                $"{latest.UsagePercent:0.0}% ocupado · " +
                $"{FormatBytes(latest.FreeBytes)} libres.";

            UpdateStorageTrendSummary(snapshots, periodLabel);
            DrawStorageChart(snapshots);
        }
        catch (Exception ex)
        {
            StorageChartStatusText.Text =
                $"No se pudo mostrar el historial: {ex.Message}";

            DrawEmptyStorageChart(
                "Ocurrió un error al preparar el gráfico.");
        }
    }

    private (DateTime FromUtc, DateTime ToUtc, string Label, bool AllHistory)
        GetSelectedStoragePeriod()
    {
        DateTime toUtc = DateTime.UtcNow;
        string? selectedTag =
            (StorageRangeComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString();

        return selectedTag switch
        {
            "24h" => (toUtc.AddHours(-24), toUtc, "las últimas 24 horas", false),
            "7d" => (toUtc.AddDays(-7), toUtc, "los últimos 7 días", false),
            "all" => (DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc),
                      toUtc, "todo el historial", true),
            _ => (toUtc.AddDays(-30), toUtc, "los últimos 30 días", false)
        };
    }

    private void UpdateStorageTrendSummary(
        IReadOnlyList<DriveStorageSnapshot> snapshots,
        string periodLabel)
    {
        if (snapshots.Count == 0)
        {
            StorageTrendSummaryText.Text = "Sin mediciones disponibles.";
            StorageTrendSummaryText.Foreground = Brushes.SlateGray;
            StorageTrendDetailText.Text =
                $"No hay datos para calcular una tendencia en {periodLabel}. " +
                "Probá con un período más amplio.";
            return;
        }

        DriveStorageTrend trend = _driveStorageTrendService.Analyze(snapshots);

        if (!trend.HasEnoughData)
        {
            StorageTrendSummaryText.Text = "Datos insuficientes para calcular la tendencia.";
            StorageTrendSummaryText.Foreground = Brushes.SlateGray;
            StorageTrendDetailText.Text =
                $"Hay {trend.SamplesCount:N0} medición en {periodLabel}. " +
                "Se necesitan al menos dos mediciones.";
            return;
        }

        string directionLabel = trend.Direction switch
        {
            DriveStorageTrendDirection.Increasing => "La ocupación está aumentando",
            DriveStorageTrendDirection.Decreasing => "La ocupación está disminuyendo",
            DriveStorageTrendDirection.Stable => "La ocupación se mantiene estable",
            _ => "Tendencia no disponible"
        };

        StorageTrendSummaryText.Text = directionLabel;
        StorageTrendSummaryText.Foreground = trend.Direction switch
        {
            DriveStorageTrendDirection.Increasing => Brushes.DarkOrange,
            DriveStorageTrendDirection.Decreasing => Brushes.ForestGreen,
            DriveStorageTrendDirection.Stable => Brushes.SlateGray,
            _ => Brushes.SlateGray
        };

        string signedPercentagePoints =
            $"{trend.UsagePercentagePointChange:+0.0;-0.0;0.0} puntos porcentuales";

        StorageTrendDetailText.Text =
            $"Ocupación: {trend.StartUsagePercent:0.0}% → {trend.EndUsagePercent:0.0}% " +
            $"({signedPercentagePoints}). " +
            $"Espacio ocupado: {FormatSignedBytes(trend.UsedBytesChange)} · " +
            $"Espacio libre: {FormatSignedBytes(trend.FreeBytesChange)}.";
    }

    private static string FormatSignedBytes(long bytes)
    {
        if (bytes == 0)
            return "0 B";

        string sign = bytes > 0 ? "+" : "−";
        return sign + FormatBytes(Math.Abs(bytes));
    }

    private void DrawStorageChart(
        IReadOnlyList<DriveStorageSnapshot> snapshots)
    {
        StorageChartCanvas.Children.Clear();

        double canvasWidth = StorageChartCanvas.ActualWidth;
        double canvasHeight = StorageChartCanvas.ActualHeight;

        if (canvasWidth < 320 || canvasHeight < 180)
            return;

        const double leftMargin = 76;
        const double rightMargin = 24;
        const double topMargin = 42;
        const double bottomMargin = 52;

        double plotWidth = canvasWidth - leftMargin - rightMargin;
        double plotHeight = canvasHeight - topMargin - bottomMargin;

        if (plotWidth <= 0 || plotHeight <= 0)
            return;

        const double bytesPerGigabyte = 1024d * 1024d * 1024d;
        bool showPercentages = StorageChartModeComboBox.SelectedIndex == 1;

        double maxAxisValue;
        string axisUnit;

        if (showPercentages)
        {
            maxAxisValue = 100d;
            axisUnit = "%";
        }
        else
        {
            double largestCapacityGb = snapshots.Max(
                snapshot => snapshot.TotalBytes / bytesPerGigabyte);

            maxAxisValue = Math.Ceiling(largestCapacityGb / 10d) * 10d;
            if (maxAxisValue <= 0)
                maxAxisValue = 10d;

            axisUnit = "GB";
        }

        double GetUsedValue(DriveStorageSnapshot snapshot)
        {
            return showPercentages
                ? snapshot.UsagePercent
                : snapshot.UsedBytes / bytesPerGigabyte;
        }

        double GetFreeValue(DriveStorageSnapshot snapshot)
        {
            return showPercentages
                ? Math.Clamp(100d - snapshot.UsagePercent, 0d, 100d)
                : snapshot.FreeBytes / bytesPerGigabyte;
        }

        double PlotX(int index)
        {
            return snapshots.Count == 1
                ? leftMargin + plotWidth / 2d
                : leftMargin + index * plotWidth / (snapshots.Count - 1d);
        }

        double PlotY(double value)
        {
            double normalized = Math.Clamp(value / maxAxisValue, 0d, 1d);
            return topMargin + plotHeight * (1d - normalized);
        }

        // Líneas de cuadrícula y etiquetas del eje vertical.
        for (int tick = 0; tick <= 4; tick++)
        {
            double y = topMargin + plotHeight * tick / 4d;
            double labelValue = maxAxisValue * (4 - tick) / 4d;

            AddChartLine(
                StorageChartCanvas,
                leftMargin,
                y,
                leftMargin + plotWidth,
                y,
                new SolidColorBrush(Color.FromRgb(229, 234, 241)),
                1d);

            AddChartText(
                StorageChartCanvas,
                $"{labelValue:0.#} {axisUnit}",
                5,
                y - 9,
                11,
                Brushes.SlateGray,
                58,
                TextAlignment.Right);
        }

        // Ejes.
        AddChartLine(
            StorageChartCanvas,
            leftMargin,
            topMargin,
            leftMargin,
            topMargin + plotHeight,
            Brushes.LightSlateGray,
            1.2d);

        AddChartLine(
            StorageChartCanvas,
            leftMargin,
            topMargin + plotHeight,
            leftMargin + plotWidth,
            topMargin + plotHeight,
            Brushes.LightSlateGray,
            1.2d);

        var usedPoints = new PointCollection();
        var freePoints = new PointCollection();

        for (int index = 0; index < snapshots.Count; index++)
        {
            DriveStorageSnapshot snapshot = snapshots[index];
            double x = PlotX(index);

            usedPoints.Add(new Point(x, PlotY(GetUsedValue(snapshot))));
            freePoints.Add(new Point(x, PlotY(GetFreeValue(snapshot))));
        }

        var usedLine = new Polyline
        {
            Points = usedPoints,
            Stroke = Brushes.DodgerBlue,
            StrokeThickness = 2.8d,
            StrokeLineJoin = PenLineJoin.Round
        };

        var freeLine = new Polyline
        {
            Points = freePoints,
            Stroke = Brushes.MediumSeaGreen,
            StrokeThickness = 2.8d,
            StrokeLineJoin = PenLineJoin.Round
        };

        StorageChartCanvas.Children.Add(usedLine);
        StorageChartCanvas.Children.Add(freeLine);

        // Marcadores para que también sea legible con una sola captura.
        foreach (Point point in usedPoints)
            AddChartMarker(StorageChartCanvas, point, Brushes.DodgerBlue);

        foreach (Point point in freePoints)
            AddChartMarker(StorageChartCanvas, point, Brushes.MediumSeaGreen);

        // Etiquetas del eje horizontal: primera y última captura.
        if (snapshots.Count == 1)
        {
            AddChartText(
                StorageChartCanvas,
                snapshots[0].CapturedAtUtc.ToLocalTime().ToString("dd/MM HH:mm"),
                PlotX(0) - 55,
                topMargin + plotHeight + 12,
                10,
                Brushes.SlateGray,
                110,
                TextAlignment.Center);
        }
        else
        {
            AddChartText(
                StorageChartCanvas,
                snapshots[0].CapturedAtUtc.ToLocalTime().ToString("dd/MM HH:mm"),
                leftMargin,
                topMargin + plotHeight + 12,
                10,
                Brushes.SlateGray,
                110,
                TextAlignment.Left);

            AddChartText(
                StorageChartCanvas,
                snapshots[^1].CapturedAtUtc.ToLocalTime().ToString("dd/MM HH:mm"),
                leftMargin + plotWidth - 110,
                topMargin + plotHeight + 12,
                10,
                Brushes.SlateGray,
                110,
                TextAlignment.Right);
        }

        // Leyenda.
        AddChartMarker(
            StorageChartCanvas,
            new Point(canvasWidth - 190, 17),
            Brushes.DodgerBlue,
            5);

        AddChartText(
            StorageChartCanvas,
            "Ocupado",
            canvasWidth - 180,
            8,
            11,
            Brushes.SlateGray,
            65);

        AddChartMarker(
            StorageChartCanvas,
            new Point(canvasWidth - 95, 17),
            Brushes.MediumSeaGreen,
            5);

        AddChartText(
            StorageChartCanvas,
            "Libre",
            canvasWidth - 85,
            8,
            11,
            Brushes.SlateGray,
            60);
    }

    private void DrawEmptyStorageChart(string message)
    {
        StorageChartCanvas.Children.Clear();

        if (StorageChartCanvas.ActualWidth < 100 ||
            StorageChartCanvas.ActualHeight < 60)
        {
            return;
        }

        AddChartText(
            StorageChartCanvas,
            message,
            20,
            StorageChartCanvas.ActualHeight / 2d - 10,
            13,
            Brushes.SlateGray,
            Math.Max(200, StorageChartCanvas.ActualWidth - 40),
            TextAlignment.Center);
    }

    private static void AddChartLine(
        Canvas canvas,
        double x1,
        double y1,
        double x2,
        double y2,
        Brush stroke,
        double thickness)
    {
        canvas.Children.Add(new Line
        {
            X1 = x1,
            Y1 = y1,
            X2 = x2,
            Y2 = y2,
            Stroke = stroke,
            StrokeThickness = thickness
        });
    }

    private static void AddChartMarker(
        Canvas canvas,
        Point center,
        Brush fill,
        double diameter = 9d)
    {
        var marker = new Ellipse
        {
            Width = diameter,
            Height = diameter,
            Fill = fill,
            Stroke = Brushes.White,
            StrokeThickness = 1.5d
        };

        Canvas.SetLeft(marker, center.X - diameter / 2d);
        Canvas.SetTop(marker, center.Y - diameter / 2d);
        canvas.Children.Add(marker);
    }

    private static void AddChartText(
        Canvas canvas,
        string text,
        double left,
        double top,
        double fontSize,
        Brush foreground,
        double? width = null,
        TextAlignment alignment = TextAlignment.Left)
    {
        var label = new TextBlock
        {
            Text = text,
            FontSize = fontSize,
            Foreground = foreground,
            TextAlignment = alignment,
            TextWrapping = TextWrapping.NoWrap
        };

        if (width.HasValue)
            label.Width = width.Value;

        Canvas.SetLeft(label, left);
        Canvas.SetTop(label, top);
        canvas.Children.Add(label);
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

            // Actualizar las unidades y registrar una nueva medición.
            RefreshDrives();
            CaptureDriveStorageSnapshots();
            RefreshStorageHistoryChart();
            RefreshDriveStorageAlerts();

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

    // COLORES SEGÚN UTILIZACIÓN DEL DISCO
    private static Brush GetDriveUsageBrush(double usagePercent)
    {
        if (usagePercent >= 90)
            return Brushes.Firebrick;

        if (usagePercent >= 75)
            return Brushes.DarkOrange;

        return Brushes.ForestGreen;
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
        string Used,
        string Free,
        string Total,
        double UsagePercent,
        string UsageLabel,
        Brush UsageBrush
    );

    // MODELO VISUAL DE ALERTAS DE ALMACENAMIENTO
    private sealed record DriveStorageAlertRow(
        string DriveName,
        string LevelLabel,
        string UsageLabel,
        string Message,
        Brush AccentBrush,
        Brush BackgroundBrush,
        Brush BorderBrush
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
