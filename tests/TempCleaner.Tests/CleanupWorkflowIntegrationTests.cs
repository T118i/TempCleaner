
using System.Text.Json;
using TempCleaner.Core.Models;
using TempCleaner.Core.Services;
using Xunit;

namespace TempCleaner.Tests;

public sealed class CleanupWorkflowIntegrationTests
{
    [Fact]
    public async Task ExecuteAsync_WithRealWindowsStrategy_DeletesTestFileAndWritesAudit()
    {
        if (!OperatingSystem.IsWindows())
            return;

        string root = CreateTemporaryDirectory();
        string auditRoot = CreateTemporaryDirectory();

        try
        {
            string filePath = Path.Combine(root, "candidate.tmp");

            File.WriteAllText(
                filePath,
                "This file exists only for the integration test."
            );

            File.SetLastWriteTimeUtc(
                filePath,
                DateTime.UtcNow.AddDays(-10)
            );

            ICleanupLocationProvider locationProvider =
                new FixedLocationProvider(root);

            // 1. Escanear el archivo de prueba.
            var scanner = new TempScanner();

            ScanResult scanResult = await scanner.ScanAsync(
                locationProvider.GetAvailableLocations()
            );

            ScannedFile scannedFile = Assert.Single(scanResult.Files);

            Assert.NotNull(scannedFile.Identity);

            // 2. Clasificarlo como candidato para esta prueba.
            var classifiedFile = new ClassifiedFile(
                scannedFile,
                CleanupCategory.PotentialCandidate,
                "Integration test candidate"
            );

            // 3. Validarlo con el servicio real.
            var validationService = new CleanupValidationService(
                locationProvider,
                new CleanupValidator()
            );

            // 4. Preparar el plan.
            var planService = new CleanupPlanService(
                validationService
            );

            CleanupPlan plan = await planService.CreateDryRunAsync(
                new[] { classifiedFile }
            );

            Assert.Equal(1, plan.EligibleCount);

            // 5. Crear auditoría real en una carpeta independiente.
            var auditLog = new JsonLinesCleanupAuditLog(auditRoot);

            // 6. Utilizar la estrategia real de Windows.
            var deletionStrategy = new WindowsFileDeletionStrategy(
                locationProvider
            );

            var executionService = new CleanupExecutionService(
                deletionStrategy,
                auditLog
            );

            // 7. Ejecutar únicamente sobre el archivo creado por esta prueba.
            CleanupExecutionReport report =
                await executionService.ExecuteAsync(
                    plan,
                    userConfirmed: true
                );

            Assert.Equal(1, report.DeletedCount);
            Assert.Equal(0, report.RejectedCount);
            Assert.Equal(0, report.FailedCount);

            Assert.False(File.Exists(filePath));

            // 8. Comprobar el registro de auditoría.
            Assert.True(File.Exists(auditLog.LogFilePath));

            string[] lines = await File.ReadAllLinesAsync(
                auditLog.LogFilePath
            );

            Assert.Equal(2, lines.Length);

            using JsonDocument intentDocument =
                JsonDocument.Parse(lines[0]);

            using JsonDocument resultDocument =
                JsonDocument.Parse(lines[1]);

            JsonElement intent = intentDocument.RootElement;
            JsonElement result = resultDocument.RootElement;

            Assert.Equal(
                "DeleteIntent",
                intent.GetProperty("eventType").GetString()
            );

            Assert.Equal(
                "DeleteResult",
                result.GetProperty("eventType").GetString()
            );

            Assert.Equal(
                "Deleted",
                result.GetProperty("status").GetString()
            );

            Assert.Equal(
                intent.GetProperty("operationId").GetString(),
                result.GetProperty("operationId").GetString()
            );
        }
        finally
        {
            DeleteTestDirectory(root);
            DeleteTestDirectory(auditRoot);
        }
    }

    [Fact]
    public async Task ExecuteAsync_WithoutConfirmation_LeavesTestFileUntouched()
    {
        if (!OperatingSystem.IsWindows())
            return;

        string root = CreateTemporaryDirectory();
        string auditRoot = CreateTemporaryDirectory();

        try
        {
            string filePath = Path.Combine(root, "candidate.tmp");

            File.WriteAllText(
                filePath,
                "This file must remain untouched."
            );

            File.SetLastWriteTimeUtc(
                filePath,
                DateTime.UtcNow.AddDays(-10)
            );

            ICleanupLocationProvider locationProvider =
                new FixedLocationProvider(root);

            var scanner = new TempScanner();

            ScanResult scanResult = await scanner.ScanAsync(
                locationProvider.GetAvailableLocations()
            );

            ScannedFile scannedFile = Assert.Single(scanResult.Files);

            var classifiedFile = new ClassifiedFile(
                scannedFile,
                CleanupCategory.PotentialCandidate,
                "Integration test candidate"
            );

            var validationService = new CleanupValidationService(
                locationProvider,
                new CleanupValidator()
            );

            var planService = new CleanupPlanService(
                validationService
            );

            CleanupPlan plan = await planService.CreateDryRunAsync(
                new[] { classifiedFile }
            );

            var auditLog = new JsonLinesCleanupAuditLog(auditRoot);

            var executionService = new CleanupExecutionService(
                new WindowsFileDeletionStrategy(locationProvider),
                auditLog
            );

            CleanupExecutionReport report =
                await executionService.ExecuteAsync(
                    plan,
                    userConfirmed: false
                );


            Assert.Equal(1, report.NotConfirmedCount);

            // El archivo original debe permanecer intacto.
            Assert.True(File.Exists(filePath));

            // Debe existir el registro de auditoría.
            Assert.True(File.Exists(auditLog.LogFilePath));

            // Debe registrarse un único evento ItemResult.
            string[] auditLines =
                await File.ReadAllLinesAsync(auditLog.LogFilePath);

            Assert.Single(auditLines);

            Assert.Contains(
                "\"eventType\":\"ItemResult\"",
                auditLines[0]
            );

            Assert.Contains(
                "\"status\":\"NotConfirmed\"",
                auditLines[0]
            );

        }
        finally
        {
            DeleteTestDirectory(root);
            DeleteTestDirectory(auditRoot);
        }
    }

    private static string CreateTemporaryDirectory()
    {
        string path = Path.Combine(
            Path.GetTempPath(),
            $"TempCleaner.WorkflowTests.{Guid.NewGuid():N}"
        );

        Directory.CreateDirectory(path);

        return path;
    }

    private static void DeleteTestDirectory(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    private sealed class FixedLocationProvider : ICleanupLocationProvider
    {
        private readonly IReadOnlyList<ScanLocation> _locations;

        public FixedLocationProvider(string root)
        {
            _locations = new[]
            {
                new ScanLocation("Integration test", root)
            };
        }

        public IReadOnlyList<ScanLocation> GetAvailableLocations()
        {
            return _locations;
        }
    }
}
