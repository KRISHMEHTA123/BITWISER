# PC Guardian

Native Windows 11 x64 desktop diagnostics application built with C#/.NET 10 WPF.

## Current status

Phase 1 foundation is functional. The dashboard reads genuine Windows data through WMI, registry and `DriveInfo`, stores snapshots locally in SQLite, and writes rolling Serilog logs.

## Build and test

## Run on another Windows PC

Download `PCGuardian-Windows-x64/PCGuardian-win-x64-logo.zip` from this repository, extract it, and run `PCGuardian.App.exe`. This package is self-contained for Windows x64 and does not require the .NET SDK or runtime.

From this directory:

```powershell
dotnet build .\PCGuardian.slnx
dotnet test .\PCGuardian.slnx
```

Run the WPF app:

```powershell
dotnet run --project .\src\PCGuardian.App\PCGuardian.App.csproj
```

Data is stored under `%LOCALAPPDATA%\PCGuardian`. No cloud service is required.

## Privileges and limitations

The current Phase 1 dashboard runs as a standard user. It does not execute repairs, install drivers, modify services, or request administrator privileges.

WMI availability, GPU details, storage metadata, temperatures, fan speeds, SMART data, battery fields, and future driver operations depend on Windows version, hardware firmware, vendor drivers, policy, and permissions. Unsupported values are reported as unavailable; they are not fabricated.

The repair subsystem is intentionally not enabled until predefined operations, argument validation, UAC handling, logging, verification, and rollback behavior are implemented.
