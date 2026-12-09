# PC Guardian development status

Last updated: 2026-12-09

## Completed milestones

- Native WPF Windows application structure with modular Core, Windows, Infrastructure, RepairEngine, and ElevatedHelper projects.
- Real Windows system inventory and performance collection using WMI, registry, DriveInfo, and Windows performance counters.
- Real diagnostics from Windows event logs, Plug and Play problem codes, storage state, and system data.
- Explicitly approved repair operations with confirmation, progress, captured output, exit codes, and SQLite history.
- Administrator startup manifest plus elevated-helper fallback for protected operations.
- Real Plug and Play driver inventory and Windows Update driver-download operation.
- Functional navigation, reports export, history, and local-only telemetry messaging.
- Fixed section visibility overlap that caused multiple pages to render on top of each other.
- Applied the current frontend redesign direction: bright Windows 11-inspired canvas/sidebar/cards, blue/purple/orange/teal semantic accents, Segoe UI Variable fallback, reusable card/button styling, and supplied logo artwork.
- Added a working collapsible sidebar toggle while retaining all eight navigation destinations.
- Added a data-driven dashboard presentation based on the supplied dark monitoring references: health summary, real CPU/GPU/RAM/disk cards, progress visualizations, live samples, and latest findings.
- Fixed a runtime startup crash in the dashboard caused by WPF defaulting read-only metric bindings to TwoWay; all progress metrics now bind OneWay.
- Reworked the dashboard composition to closely follow the supplied monitoring reference: Home-style header, left health rail, four dark metric cards with segmented gauges, compact quick actions, and backend-bound live values.
- Reworked the dashboard styling to the requested light theme with white cards, soft blue-grey background, accessible contrast, colored metric gauges, health score/count separation, and graceful unavailable sensor text.
- Added a one-way driver search across device name, manufacturer, version, INF and hardware ID; added explicit driver status treatment.
- Added a monitoring-loop guard to prevent duplicate performance collection loops when startup or navigation actions are repeated.
- Fixed sidebar active-state rendering so the selected section, not only Dashboard, receives the selected-state styling; added dashboard refresh loading feedback.
- Added a real-time Performance page with custom WPF line charts for CPU, memory, disk, and GPU samples; null sensor values render as gaps/empty state.
- Added a dedicated Driver Manager page with searchable/category-filtered inventory, status badges, scrolling table layout, selected-driver metadata, and the existing safe Windows Update download workflow.
- Fixed cross-page scroll-position leakage by resetting the content viewport whenever navigation changes section; this prevents clipped headings and stale page offsets.
- Fixed the GPU unavailable-state overlap by constraining the gauge value and label inside a centered overlay; kept health score text on one readable line and reduced sidebar branding sizes to avoid clipping.
- Added a visible diagnostics empty state inside the results card so an unrun scan is distinguishable from a blank or failed result.

## Verification

- `dotnet build PCGuardian.slnx`: passed with zero warnings and zero errors.
- `dotnet test PCGuardian.slnx --no-restore`: 8 tests passed.
- Dashboard redesign build/test milestone: build passed with zero warnings/errors; 8 tests passed.
- Runtime smoke test: visible responding `PC Guardian` window confirmed after elevation.
- Reference dashboard smoke test: visible responding window confirmed with no new .NET runtime errors.
- Light redesign milestone: build passed with zero warnings/errors; 8 tests passed; elevated window responded successfully.
- Navigation/loading verification milestone: build passed with zero warnings/errors; 8 tests passed; elevated window responded successfully.
- Performance/driver milestone: build passed with zero warnings/errors; 8 tests passed; elevated process remained alive during runtime smoke validation.
- UI overlap/empty-state milestone: build passed with zero warnings/errors; 8 tests passed; elevated `PC Guardian` window responded successfully.
- Narrow-window gauge overlap correction: constrained dashboard metric description panels and preserved gauge spacing so live values cannot draw over CPU/GPU/RAM/storage details; build passed with zero warnings/errors and 8 tests passed.

## Known limitations

- GPU utilization and temperatures remain unavailable unless Windows exposes a supported sensor; the UI reports unavailable rather than fabricating values.
- Protected repair operations require administrator rights. The app requests elevation once at startup through the application manifest.
- Driver downloads use Windows Update's COM API and download applicable packages; they do not silently install or reboot.
