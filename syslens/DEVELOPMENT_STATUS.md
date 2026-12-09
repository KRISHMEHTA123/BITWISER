# PC Guardian Development Status

Last updated: 2026-12-09

## Current milestone

Phase 4 in progress. Native foundation, live performance sampling, deterministic diagnostics, and a user-confirmed Repair Center are implemented.

## Repository audit

- Supplied project: BitWiser SysLens.
- Existing backend: Python 3.14, FastAPI/Uvicorn, psutil, REST and WebSocket endpoints.
- Existing frontend: React 18, TypeScript, Vite, Tailwind, Recharts, Zustand, TanStack Table.
- The complete PC Guardian PRD was supplied as an attachment and read in full.
- The project directory is not a Git working tree, so changes cannot currently be compared or committed through Git.

## Environment audit

- Windows 11 Home Single Language, 64-bit, build 26300.
- .NET host: 8.0.15.
- .NET runtimes: Microsoft.NETCore.App 6.0.36 and 8.0.15; Microsoft.WindowsDesktop.App 6.0.36 and 8.0.15.
- .NET SDK: 10.0.405 installed through the official Microsoft package exposed by WinGet.
- Visual Studio / `vswhere.exe`: not detected.
- Windows SDK registry installation: not detected.
- Node.js and npm are installed and the existing web build succeeds.

The .NET 10 SDK includes the Windows desktop targeting support needed to build the initial WPF project from the CLI; Visual Studio is not required for this first build.

## Baseline verification

- Frontend `npm run build`: passed.
- Backend tests: 11 passed, 1 failed.
- Existing failure: `test_protected_processes_cannot_be_terminated`; on Windows, PID 1 is not present, so the implementation returns “Process is no longer running” before the test's protected-process assertion.

## PRD mapping

Phase 1 requires a native WPF dashboard with genuine Windows system information, CPU/RAM/GPU/storage identification, Windows version information, SQLite persistence, structured logging, and graceful error handling. The old React/FastAPI UI will not be used by the new application.

## Completed milestones

- Created a non-destructive archive at `../archives/syslens-prototype-20261209.zip`.
- Installed and verified .NET SDK 10.0.405 through WinGet.
- Created `PCGuardian.slnx` with App, Core, Windows, Infrastructure, RepairEngine, ElevatedHelper, and Tests projects.
- Implemented real Windows collectors for OS, CPU, physical memory, GPU identity/driver version, and ready storage volumes.
- Implemented SQLite persistence for the initial schema tables using EF Core.
- Implemented rolling Serilog files under `%LOCALAPPDATA%\PCGuardian\logs`.
- Implemented a WPF dashboard with a functional refresh action and real collector-backed values.
- Added collector and persistence tests.
- Added live performance collection using Windows Performance Counters and WMI for CPU, RAM, disk activity, and optional battery telemetry.
- Added cancellable one-second monitoring with 60 in-memory samples and SQLite persistence.
- Added live dashboard values and recent sample history; unsupported GPU utilization and battery data remain explicitly unavailable.
- Added deterministic diagnostics for recent System/Application error events, Plug-and-Play problem codes, and low storage conditions.
- Added evidence, severity, confidence, source, and event-code fields for diagnostic findings.
- Added explicit dashboard diagnostics action and SQLite persistence for findings. No repair commands are executed.
- Added a predefined repair catalog for SFC verification, DISM component-store scanning, DNS cache clearing, and non-destructive CHKDSK scanning.
- Added risk and permission metadata, explicit confirmation gates, standard-user/admin checks, safe `ProcessStartInfo.ArgumentList` execution, output/error capture, timeout/cancellation, and result verification fields.
- Added repair-history persistence and tests proving unconfirmed and administrator-only operations do not start processes.
- Added a WPF Repair Center that displays the approved operation catalog with risk and permission metadata.
- Added an explicit confirmation service boundary before any approved operation can execute.
- Added repair execution result/status orchestration in the main view model and persistence of every attempted result.
- Added a fixed Windows Update driver-download operation that searches real applicable driver updates and downloads packages without installing or rebooting.
- Added a scoped UAC elevated-helper path for administrator-only SFC/DISM operations. The helper accepts only catalog operation IDs, writes a structured result, and cannot run arbitrary commands.
- Fixed elevated-helper deployment: the helper DLL and runtime files are now copied beside the helper EXE, preventing the previous Windows “application to execute does not exist” failure.
- Added Repair Center progress state and an indeterminate progress bar while waiting for UAC, running an approved command, and processing its result.
- Improved repair result reporting: nonzero diagnostic exit codes are shown as “completed with findings” rather than an opaque failure, with exit code, stdout, and stderr visible in the Repair Center.
- Configured the WPF application manifest with `requireAdministrator`, so Windows requests UAC once at application startup instead of prompting again for each administrator-only check.
- Added `run-pcguardian.cmd`, which launches the manifest-elevated app through PowerShell `Start-Process -Verb RunAs`; this avoids the `dotnet run` elevation-host error.
- Replaced the vulnerable transitive SQLite native package resolution with `SQLitePCLRaw.lib.e_sqlite3` 2.1.14. Vulnerability scan now reports no vulnerable packages, and build completes with zero warnings.
- The driver-download operation uses Windows Update APIs through a bounded PowerShell command; it is not an arbitrary command runner and requires explicit confirmation.
- No repair operation was executed during this milestone; smoke validation only starts the application.
- Repaired dashboard presentation issues: corrected invalid inline performance bindings, removed encoding artifacts from user-facing text, limited diagnostics display to 25 findings with an internal scroll area, and improved dashboard/sidebar copy.
- Improved the screenshot-reported layout: sidebar now uses explicit header/content/footer rows with a wider navigation column, and Repair Center header status has spacing.
- Added functional section navigation for Dashboard, Diagnostics, Drivers, Repair, Performance, Hardware, History and Reports, and Settings.
- Added real WMI-backed driver inventory with refresh action and the existing confirmed Windows Update driver-download action.
- Audited the navigation build and fixed the invalid `Win32_PnPSignedDriver` WMI query that caused the Drivers section to fail at runtime; driver inventory now loads automatically at startup.
- Added an integration test for real driver inventory collection. Test suite now passes 8/8.
- Fixed section rendering overlap: navigation panels now expose native WPF `Visibility` values, so only the selected section is rendered instead of all panels stacking over one another.
- Restyled the WPF shell toward the supplied reference UI: lavender canvas, white sidebar/cards, purple navigation, green action color, rounded card system, and a native vector PC Guardian shield mark.
- Added report export to local `%LOCALAPPDATA%\PCGuardian\reports` using collected system, diagnostic, and performance data.
- Rebuilt and relaunched after closing the prior app instance that had locked the executable; the corrected WPF window is responsive.
- `dotnet build PCGuardian.slnx`: passed with 6 dependency advisory warnings.
- `dotnet test PCGuardian.slnx`: 7 passed, 0 failed.
- WPF smoke launch: passed; the app started, collected a live snapshot, created `%LOCALAPPDATA%\PCGuardian\pcguardian.db`, and logged a successful collection.
- Phase 2 smoke run: passed; the app ran the background sampler and updated the local SQLite database without leaving a process running.

## Partial or pending

- Temperature sensors, richer battery details, GPU engine utilization, charts, driver inventory, and navigation modules are not yet implemented.
- Repair Center currently exposes only the predefined bounded operations; administrator-only entries explain the requirement and remain blocked when the app is not elevated.
- Windows Update may return no driver updates, may require the Windows Update service/network, and does not guarantee the newest OEM package. Laptop-specific graphics, chipset, Wi-Fi, Bluetooth, and firmware packages should be evaluated against the Acer support catalog before installation.
- No repair operation has been executed during development; tests use validation gates and mocks only.
- The elevated helper now launches through the Windows `runas` verb and returns structured results through a temporary file. It accepts only catalog operation IDs; no arbitrary command or shell input is accepted.
- EF Core currently resolves `SQLitePCLRaw.lib.e_sqlite3` 2.1.11 and reports NU1903 high-severity advisory. This must be resolved or explicitly risk-accepted before release packaging.

## Proposed target architecture

1. Native Windows shell: .NET 10 WPF.
2. Application/core layer: platform-independent contracts, domain models, health rules, permissions, and orchestration.
3. Windows collectors: isolated adapters for performance counters, WMI/CIM, ETW, Win32 APIs, and Windows services, each reporting availability and permission errors explicitly.
4. Persistence: local SQLite through EF Core, with migrations and bounded retention.
5. UI/view models: observable state fed by real collector snapshots; no fabricated fallback performance data.
6. Tests: unit tests for rules and transformations, integration tests for collectors where the host supports them, and a packaging/smoke test.

## Phase 1 implementation sequence

1. Create a recovery archive of the old SysLens prototype.
2. Create the solution and projects with explicit boundaries: App, Core, Windows, Infrastructure, RepairEngine, ElevatedHelper, and Tests.
4. Implement the first real Windows collectors required by the PRD, with capability/permission status in every result.
5. Implement the Phase 1 UI against collector-backed view models.
6. Build, run tests, and perform a live smoke test after each milestone.
7. Document administrator-only capabilities and known hardware limitations in the project docs.

## Known limitations to validate against the PRD

- CPU, memory, disk, network, process, service, and battery data are generally available through Windows APIs, but some counters require elevated access or have hardware/driver-dependent availability.
- GPU utilization, VRAM, fan speed, temperatures, SMART health, and detailed sensor telemetry are not uniformly exposed by Windows; these require vendor APIs, documented performance counters, or optional hardware-monitoring integrations.
- ETW and some system-wide process/security data may require administrator permissions and can be blocked by policy or endpoint security software.
- Laptop battery and thermal readings can be absent, stale, or vendor-specific.
- A native WPF build can now be verified with the installed .NET 10 SDK; Visual Studio remains optional.

## Next milestone

Improve post-operation verification/history display and begin the next PRD module (driver inventory) after validating the current Repair Center. No unrestricted shell or automatic repair path will be added.
