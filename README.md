# TempCleaner

TempCleaner is a Windows desktop cleanup utility built with C# and .NET 10.

Its goal is to help users identify unnecessary temporary files, understand
how much storage they can recover, and safely clean selected locations.

## Architecture

- TempCleaner.App: Windows Presentation Foundation (WPF) interface.
- TempCleaner.Core: Core business logic and cleanup engine.
- TempCleaner.Tests: Automated unit tests using xUnit.

## Development

- Language: C#
- Framework: .NET 10 LTS
- UI: WPF
- Testing: xUnit
- Version control: Git

## Safety principles

- Scan explicitly approved locations.
- Preview files before deleting them.
- Never delete files without explicit user confirmation.
- Skip inaccessible or locked files.
- Avoid critical Windows directories and protected data.

## Project status

Early development. The initial solution structure and project references
have been created and successfully built.
