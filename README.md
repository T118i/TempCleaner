# TempCleaner

**Aplicación de escritorio para Windows desarrollada con C# y .NET 10.**

TempCleaner es una herramienta de escritorio diseñada para analizar archivos temporales, evaluar operaciones de limpieza, monitorear el almacenamiento de las unidades y analizar su evolución histórica.

El proyecto está enfocado en la seguridad, la separación de responsabilidades, la persistencia de datos y las pruebas automatizadas.

---

# 🇦🇷 Español

## Capturas de pantalla

### Vista principal

![Vista principal de TempCleaner](docs/screenshots/dashboard.png)

### Historial y tendencias de almacenamiento

![Historial y tendencias de almacenamiento](docs/screenshots/storage-history.png)

## Características principales

### 1. Análisis de archivos temporales
- Escaneo de ubicaciones autorizadas.
- Clasificación de archivos según su posibilidad de limpieza.
- Identificación de archivos protegidos.
- Detección de elementos que requieren revisión.
- Visualización de tamaños, ubicaciones y resultados.

### 2. Sistema de limpieza segura
- Validación de archivos antes de ejecutar operaciones.
- Simulación de limpieza mediante Dry Run.
- Confirmación explícita antes de eliminar archivos.
- Registro de operaciones y resultados.
- Historial persistente de limpieza.

**Importante:** actualmente, las operaciones de limpieza funcionan exclusivamente en modo demostración. TempCleaner trabaja con archivos ficticios creados por la propia aplicación. No elimina archivos temporales reales de Windows.

### 3. Monitoreo de almacenamiento
- Detección de unidades disponibles.
- Visualización del espacio ocupado, libre y total.
- Indicadores visuales de utilización.
- Alertas de advertencia a partir del 75 % de ocupación.
- Alertas críticas a partir del 90 %.

### 4. Historial y gráficos de almacenamiento
- Registro persistente de mediciones.
- Capturas automáticas al iniciar, cada 15 minutos y al ejecutar un análisis.
- Gráficos históricos por unidad.
- Visualización en gigabytes (GB) o porcentajes.
- Filtros de 24 horas, 7 días, 30 días y todo el historial disponible.
- Análisis de tendencias de almacenamiento.
- Identificación de crecimiento, disminución o estabilidad del espacio utilizado.

## Arquitectura del proyecto

La solución está organizada en tres proyectos:

| Proyecto | Responsabilidad |
|---|---|
| `TempCleaner.App` | Interfaz gráfica desarrollada con WPF. |
| `TempCleaner.Core` | Modelos, servicios y lógica de negocio. |
| `TempCleaner.Tests` | Pruebas automatizadas con xUnit. |

## Tecnologías utilizadas

- C#
- .NET 10
- WPF (Windows Presentation Foundation)
- LINQ
- JSON y JSON Lines
- xUnit
- Git
- GitHub

## Estructura del proyecto

```text
TempCleaner/
├── src/
│   ├── TempCleaner.App/
│   │   ├── MainWindow.xaml
│   │   └── MainWindow.xaml.cs
│   │
│   └── TempCleaner.Core/
│       ├── Models/
│       └── Services/
│
├── tests/
│   └── TempCleaner.Tests/
│
├── TempCleaner.sln
├── global.json
└── README.md
```

## Instalación y ejecución

### Requisitos

- Windows.
- SDK de .NET 10.
- Git.

### Clonar el repositorio

```powershell
git clone https://github.com/T118i/TempCleaner.git
cd TempCleaner
```

### Restaurar dependencias

```powershell
dotnet restore .\TempCleaner.sln
```

### Compilar

```powershell
dotnet build .\TempCleaner.sln
```

### Ejecutar pruebas

```powershell
dotnet test .\TempCleaner.sln
```

El proyecto cuenta actualmente con **91 pruebas automatizadas**.

### Ejecutar la aplicación

```powershell
dotnet run --project .\src\TempCleaner.App\TempCleaner.App.csproj
```

## Persistencia de datos

TempCleaner almacena sus registros localmente en:

`%LOCALAPPDATA%\TempCleaner\Logs\`

Archivos principales:

- `cleanup-audit.jsonl`: auditoría de las operaciones de limpieza.
- `storage-history.jsonl`: historial de mediciones de almacenamiento.

Las mediciones de almacenamiento son consultas de solo lectura y no modifican el contenido de los discos.

## Seguridad y consideraciones

- Las operaciones de limpieza están limitadas al modo demostración.
- Los archivos se validan antes de una operación.
- Se requiere confirmación explícita para continuar.
- Las operaciones quedan registradas en un historial de auditoría.
- El monitoreo de almacenamiento no modifica ni elimina archivos.
- La lógica de negocio está separada de la interfaz gráfica.

## Estado del proyecto

TempCleaner es un proyecto personal de desarrollo de software en evolución.

La versión actual incluye análisis de archivos, flujos de limpieza de demostración, auditoría, monitoreo de unidades, alertas inteligentes, gráficos históricos y análisis de tendencias.

Entre las futuras mejoras se contempla ampliar las funcionalidades, mejorar los reportes y preparar una distribución ejecutable para Windows.

---

# 🇬🇧 English

## Overview

TempCleaner is a Windows desktop application developed with C# and .NET 10.

It is designed to analyze temporary files, evaluate cleanup operations, monitor disk usage, and track storage changes over time.

The project focuses on safety, separation of concerns, data persistence, and automated testing.

## Screenshots

### Main Dashboard

![TempCleaner main dashboard](docs/screenshots/dashboard.png)

### Storage History and Trends

![Storage history and trends](docs/screenshots/storage-history.png)

## Main Features

### 1. Temporary File Analysis
- Scan approved locations.
- Classify files according to cleanup suitability.
- Identify protected files.
- Detect items requiring additional review.
- Display file sizes, locations, and analysis results.

### 2. Safe Cleanup Workflow
- Validate files before executing operations.
- Preview cleanup operations using a Dry Run workflow.
- Require explicit user confirmation.
- Record cleanup operations and their results.
- Maintain a persistent cleanup history.

**Important:** Cleanup operations currently run exclusively in demonstration mode. TempCleaner only works with fictitious files created by the application. Real Windows temporary files are not deleted.

### 3. Disk Storage Monitoring
- Detect available storage drives.
- Display used, free, and total disk capacity.
- Provide visual disk utilization indicators.
- Generate warnings when disk usage reaches 75%.
- Generate critical alerts when disk usage reaches 90%.

### 4. Storage History and Charts
- Persist storage measurements.
- Automatically capture measurements at startup, every 15 minutes, and whenever an analysis is run.
- Display historical charts for individual drives.
- Switch between gigabytes (GB) and percentage views.
- Filter historical data by 24 hours, 7 days, 30 days, or all available history.
- Analyze storage utilization trends.
- Identify increasing, decreasing, or stable disk usage.

## Project Architecture

The solution is organized into three projects:

| Project | Responsibility |
|---|---|
| `TempCleaner.App` | WPF desktop user interface. |
| `TempCleaner.Core` | Models, services, and business logic. |
| `TempCleaner.Tests` | Automated tests using xUnit. |

## Technologies

- C#
- .NET 10
- WPF (Windows Presentation Foundation)
- LINQ
- JSON and JSON Lines
- xUnit
- Git
- GitHub

## Project Structure

```text
TempCleaner/
├── src/
│   ├── TempCleaner.App/
│   │   ├── MainWindow.xaml
│   │   └── MainWindow.xaml.cs
│   │
│   └── TempCleaner.Core/
│       ├── Models/
│       └── Services/
│
├── tests/
│   └── TempCleaner.Tests/
│
├── TempCleaner.sln
├── global.json
└── README.md
```

## Getting Started

### Requirements

- Windows operating system.
- .NET 10 SDK.
- Git.

### Clone the repository

```powershell
git clone https://github.com/T118i/TempCleaner.git
cd TempCleaner
```

### Restore dependencies

```powershell
dotnet restore .\TempCleaner.sln
```

### Build the solution

```powershell
dotnet build .\TempCleaner.sln
```

### Run automated tests

```powershell
dotnet test .\TempCleaner.sln
```

The project currently includes **91 automated tests**.

### Run the application

```powershell
dotnet run --project .\src\TempCleaner.App\TempCleaner.App.csproj
```

## Data Persistence

TempCleaner stores local data under:

`%LOCALAPPDATA%\TempCleaner\Logs\`

Main files:

- `cleanup-audit.jsonl`: cleanup operation audit records.
- `storage-history.jsonl`: persistent storage measurements.

Storage monitoring is read-only and does not modify disk contents.

## Safety and Design Principles

- Cleanup operations are restricted to demonstration data.
- Files are validated before cleanup execution.
- Destructive operations require explicit confirmation.
- Cleanup operations are recorded in a persistent audit log.
- Storage monitoring does not delete or modify files.
- Business logic is separated from the user interface.

## Project Status

TempCleaner is an evolving personal software engineering project.

The current version includes file analysis, a demonstration-only cleanup workflow, audit logging, disk monitoring, intelligent storage alerts, historical charts, and storage trend analysis.

Future improvements may include expanded reporting, additional functionality, and a Windows executable distribution.

---

**Developed as a personal software engineering portfolio project.**

**Desarrollado como proyecto personal de portfolio de ingeniería de software.**