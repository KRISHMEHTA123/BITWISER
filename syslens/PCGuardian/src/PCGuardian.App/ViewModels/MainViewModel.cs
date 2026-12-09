using PCGuardian.Core.Interfaces;
using PCGuardian.Core.Models;
using Serilog;
using System.Windows.Input;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;

namespace PCGuardian.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly ISystemInformationCollector _collector;
    private readonly ISnapshotStore _snapshotStore;
    private readonly ILogger _logger;
    private readonly IPerformanceCollector _performanceCollector;
    private readonly IDiagnosticScanner _diagnosticScanner;
    private readonly IDriverInventoryCollector _driverInventoryCollector;
    private readonly IDriverUpdateScanner _driverUpdateScanner;
    private bool _isScanningDriverUpdates;
    private DateTimeOffset? _lastDriverUpdateScan;
    private string _driverUpdateStatus = "Scan Windows Update for packages applicable to this PC.";
    private readonly IRepairEngine _repairEngine;
    private readonly IRepairApprovalService _repairApprovalService;
    private readonly CancellationTokenSource _monitorCancellation = new();
    private string _statusText = "Ready to collect system information.";
    private string _errorText = string.Empty;
    private bool _isBusy;
    private bool _isDiagnosing;
    private readonly SemaphoreSlim _repairHistoryGate = new(1, 1);
    private IReadOnlyList<RepairActivityRow> _repairHistory = [];
    private string _repairHistoryStatus = "Repair history has not been loaded.";
    private bool _hasCompletedDiagnostics;
    private bool _quickDiagnosticScan;
    private bool _lastScanWasQuick;
    private int _completedDiagnosticChecks;
    private string _diagnosticActivity = "No scan has run in this session.";
    private string _diagnosticError = string.Empty;
    private DateTimeOffset? _lastDiagnosticScan;
    private bool _isRepairing;
    private string _repairStatus = "No repair operation has been run.";
    private string _repairProgress = string.Empty;
    private string _repairDetails = string.Empty;
    private string _currentSection = "Dashboard";
    private string _driverStatus = "Driver inventory has not been collected.";
    private bool _isCollectingDrivers;
    private string _driverSearchText = string.Empty;
    private string _driverCategoryFilter = "All drivers";
    private DriverInformation? _selectedDriver;
    private string _reportStatus = string.Empty;
    private SystemSnapshot? _snapshot;

    public MainViewModel(ISystemInformationCollector collector, ISnapshotStore snapshotStore, IPerformanceCollector performanceCollector, IDiagnosticScanner diagnosticScanner, IDriverInventoryCollector driverInventoryCollector, IDriverUpdateScanner driverUpdateScanner, IRepairEngine repairEngine, IRepairApprovalService repairApprovalService, ILogger logger)
    {
        _collector = collector;
        _snapshotStore = snapshotStore;
        _logger = logger;
        _performanceCollector = performanceCollector;
        _diagnosticScanner = diagnosticScanner;
        _driverInventoryCollector = driverInventoryCollector;
        _driverUpdateScanner = driverUpdateScanner;
        ScanDriverUpdatesCommand = new AsyncRelayCommand(ScanDriverUpdatesAsync);
        _repairEngine = repairEngine;
        _repairApprovalService = repairApprovalService;
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        RunDiagnosticsCommand = new AsyncRelayCommand(() => ScanDiagnosticsAsync());
        RunPreferredDiagnosticsCommand = new AsyncRelayCommand(() => ScanDiagnosticsAsync(_preferences.PreferQuickScan));
        SavePreferencesCommand = new AsyncRelayCommand(SavePreferencesAsync);
        ResetPreferencesCommand = new AsyncRelayCommand(ResetPreferencesAsync);
        QuickDiagnosticsCommand = new AsyncRelayCommand(() => ScanDiagnosticsAsync(quick: true));
        RunRepairCommand = new AsyncParameterRelayCommand<RepairOperationDefinition>(RunRepairAsync);
        RunRecommendedChecksCommand = new AsyncRelayCommand(() => RunRepairSequenceAsync(RecommendedChecks));
        RefreshRepairDataCommand = new AsyncRelayCommand(RefreshRepairHistoryAsync);
        NavigateCommand = new AsyncParameterRelayCommand<string>(NavigateAsync);
        RefreshDriversCommand = new AsyncRelayCommand(RefreshDriversAsync);
        ExportReportCommand = new AsyncRelayCommand(ExportReportAsync);
        RefreshHistoryCommand = new AsyncRelayCommand(RefreshHistoryAsync);
        GenerateHistoryReportCommand = new AsyncParameterRelayCommand<string>(GenerateHistoryReportAsync);
        ExportHistoryCommand = new AsyncRelayCommand(ExportHistoryAsync);
        foreach (var operation in _repairEngine.GetAvailableOperations()) RepairOperations.Add(operation);
    }

    public ICommand RefreshCommand { get; }
    public ICommand RunDiagnosticsCommand { get; }
    public ICommand QuickDiagnosticsCommand { get; }
    public ICommand RunRepairCommand { get; }
    public ICommand RunRecommendedChecksCommand { get; }
    public ICommand RefreshRepairDataCommand { get; }
    public IEnumerable<RepairOperationDefinition> RecommendedChecks =>
        RepairOperations.Where(operation => operation.IsDiagnosticOnly && operation.Risk == RepairRisk.Low);
    public int RecommendedCheckCount => RecommendedChecks.Count();
    public IReadOnlyList<RepairActivityRow> RepairHistory => _repairHistory;
    public IEnumerable<RepairActivityRow> RecentRepairActivity => RepairHistory.Take(5);
    public int RecentRepairSuccessCount => RepairHistory.Count(row => row.Status == "Succeeded");
    public string RepairHistoryStatus => _repairHistoryStatus;
    public sealed record RepairActivityRow(string Name, DateTimeOffset Timestamp, string Status, string Details);
    public ICommand NavigateCommand { get; }
    public ICommand RefreshDriversCommand { get; }
    public ICommand ExportReportCommand { get; }
    public ObservableCollection<PerformanceSample> PerformanceHistory { get; } = new();
    public ObservableCollection<DiagnosticFinding> DiagnosticFindings { get; } = new();
    public ObservableCollection<RepairOperationDefinition> RepairOperations { get; } = new();
    public RepairOperationDefinition? DriverDownloadOperation => RepairOperations.FirstOrDefault(item => item.Id == "windows-update.download-drivers");
    public string StatusText { get => _statusText; private set => SetProperty(ref _statusText, value); }
    public string ErrorText { get => _errorText; private set => SetProperty(ref _errorText, value); }
    public bool IsBusy { get => _isBusy; private set => SetProperty(ref _isBusy, value); }
    public string OperatingSystem => _snapshot is null ? "Unavailable" : $"{_snapshot.OperatingSystem.Caption} {_snapshot.OperatingSystem.Version} (build {_snapshot.OperatingSystem.Build})";
    public bool HasSystemSnapshot => _snapshot is not null;
    public string WindowsEdition => _snapshot?.OperatingSystem.Caption ?? "Windows information unavailable";
    public string WindowsVersion => _snapshot is null ? "Waiting for system information" :
        $"Version {_snapshot.OperatingSystem.Version} (build {_snapshot.OperatingSystem.Build})";
    public string DeviceName => Environment.MachineName;
    public string AppAccount => Environment.UserName;
    public string SystemType => $"{(Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit")} Windows · {System.Runtime.InteropServices.RuntimeInformation.OSArchitecture}";
    public string LastBoot => _snapshot?.Configuration?.LastBoot is { } boot
        ? $"{boot.LocalDateTime:g} · uptime {Environment.TickCount64 / 3600000}h {Environment.TickCount64 / 60000 % 60}m"
        : "Unavailable";

    public IReadOnlyList<SystemInfoRow> HardwareInfoRows =>
    [
        new("Processor", $"{CpuName}{Environment.NewLine}{CpuDetails}"),
        new("Graphics", GpuDetails),
        new("Memory", MemoryDetails),
        new("Storage", StorageDetails),
        new("Display", _snapshot?.Configuration?.Displays ?? "Unavailable"),
        new("Audio", _snapshot?.Configuration?.AudioDevices ?? "Unavailable"),
        new("Network", _snapshot?.Configuration?.ConnectedAdapters ?? "Unavailable")
    ];

    public IReadOnlyList<SystemInfoRow> SystemInfoRows =>
    [
        new("Operating system", WindowsEdition),
        new("Version", _snapshot?.OperatingSystem.Version ?? "Unavailable"),
        new("OS build", _snapshot?.OperatingSystem.Build ?? "Unavailable"),
        new("Installed on", _snapshot?.Configuration?.InstalledAt?.LocalDateTime.ToString("d") ?? "Unavailable"),
        new("System type", SystemType),
        new("BIOS", _snapshot?.Configuration?.Bios ?? "Unavailable"),
        new("Secure Boot", _snapshot?.Configuration?.SecureBootEnabled switch { true => "Enabled", false => "Disabled", _ => "Unavailable" }),
        new("TPM specification", _snapshot?.Configuration?.TpmSpecification ?? "Unavailable")
    ];

    public sealed record SystemInfoRow(string Label, string Value);

    public string CreateSystemInfoSummary() => string.Join(Environment.NewLine,
        new[] { "PC Guardian · System Information", LastUpdated, $"Device: {DeviceName}", $"Last boot: {LastBoot}", "" }
            .Concat(SystemInfoRows.Concat(HardwareInfoRows).Select(row => $"{row.Label}: {row.Value}"))
            .Append($"Battery: {BatteryText}")
            .Append($"Diagnostic status: {HealthStatus}"));

    public string CpuName => _snapshot?.Cpu.Name ?? "Unavailable";
    public string CpuDetails => _snapshot is null ? "Unavailable" : $"{_snapshot.Cpu.PhysicalCores} cores / {_snapshot.Cpu.LogicalProcessors} logical processors";
    public string MemoryDetails => _snapshot is null ? "Unavailable" : $"{FormatBytes(_snapshot.Memory.TotalBytes)} installed | {FormatBytes(_snapshot.Memory.AvailableBytes)} available";
    public string GpuDetails => _snapshot is null || _snapshot.Gpus.Count == 0 ? "Unavailable on this system" : string.Join(Environment.NewLine, _snapshot.Gpus.Select(gpu => $"{gpu.Name} | {FormatBytes(gpu.AdapterMemoryBytes)} | driver {gpu.DriverVersion ?? "Unavailable"}"));
    public string StorageDetails => _snapshot is null || _snapshot.Storage.Count == 0 ? "Unavailable" : string.Join(Environment.NewLine, _snapshot.Storage.Select(drive => $"{drive.Drive} | {FormatBytes(drive.AvailableBytes)} free of {FormatBytes(drive.TotalBytes)}"));
    public string LastUpdated => _snapshot is null ? "Not collected" : $"Last collected {_snapshot.Timestamp.LocalDateTime:G}";
    public string IssuesDetails => _snapshot is null || _snapshot.Issues.Count == 0 ? "No collection issues reported." : string.Join(Environment.NewLine, _snapshot.Issues.Select(issue => $"{issue.Category}: {issue.Message}"));
    public PerformanceSample? LatestPerformanceSample => PerformanceHistory.FirstOrDefault();
    public string CpuUsageText => FormatPercent(LatestPerformanceSample?.CpuUsagePercent);
    public string MemoryUsageText => FormatPercent(LatestPerformanceSample?.MemoryUsagePercent);
    public string DiskUsageText => FormatPercent(LatestPerformanceSample?.DiskActivePercent);
    public string GpuUsageText => FormatPercent(LatestPerformanceSample?.GpuUsagePercent);
    public string BatteryText => LatestPerformanceSample?.BatteryPercent is double battery ? $"{battery:0}%" : "Unavailable";
    public string MonitoringStatus => !IsMonitoringEnabled ? "Monitoring is paused. Existing readings are retained."
        : $"Sampling every {_preferences.SamplingSeconds} sec · {PerformanceHistory.Count} readings in this session";
    public bool IsDiagnosing { get => _isDiagnosing; private set => SetProperty(ref _isDiagnosing, value); }
    public string DiagnosticStatus => IsDiagnosing ? "Scanning Windows event logs, devices and storage..." : !_hasCompletedDiagnostics ? "No diagnostic scan has been run." : $"{DiagnosticFindings.Count} evidence-backed finding(s) shown";
    public bool IsDiagnosticEmpty => !IsDiagnosing && DiagnosticFindings.Count == 0;
    public bool IsRepairing { get => _isRepairing; private set => SetProperty(ref _isRepairing, value); }
    public string RepairStatus { get => _repairStatus; private set => SetProperty(ref _repairStatus, value); }
    public string RepairProgress { get => _repairProgress; private set => SetProperty(ref _repairProgress, value); }
    public string RepairDetails { get => _repairDetails; private set => SetProperty(ref _repairDetails, value); }
    public string CurrentSection { get => _currentSection; private set { if (SetProperty(ref _currentSection, value)) NotifySectionVisibility(); } }
    public Visibility IsDashboardVisible => SectionVisibility("Dashboard");
    public Visibility IsDiagnosticsVisible => SectionVisibility("Diagnostics");
    public Visibility IsDriversVisible => SectionVisibility("Drivers");
    public Visibility IsRepairVisible => SectionVisibility("Repair");
    public Visibility IsPerformanceVisible => SectionVisibility("Performance");
    public Visibility IsHardwareVisible => SectionVisibility("Hardware");
    public Visibility IsHistoryVisible => SectionVisibility("History");
    public Visibility IsSettingsVisible => SectionVisibility("Settings");
    public Visibility IsLegacyDashboardVisible => Visibility.Collapsed;
    public Visibility IsLegacyPerformanceVisible => Visibility.Collapsed;
    public Visibility IsLegacyDriversVisible => Visibility.Collapsed;
    public string DashboardNavBackground => NavBackground("Dashboard");
    public string DiagnosticsNavBackground => NavBackground("Diagnostics");
    public string DriversNavBackground => NavBackground("Drivers");
    public string RepairNavBackground => NavBackground("Repair");
    public string PerformanceNavBackground => NavBackground("Performance");
    public string HardwareNavBackground => NavBackground("Hardware");
    public string HistoryNavBackground => NavBackground("History");
    public string SettingsNavBackground => NavBackground("Settings");
    public string DashboardNavForeground => NavForeground("Dashboard");
    public string DiagnosticsNavForeground => NavForeground("Diagnostics");
    public string DriversNavForeground => NavForeground("Drivers");
    public string RepairNavForeground => NavForeground("Repair");
    public string PerformanceNavForeground => NavForeground("Performance");
    public string HardwareNavForeground => NavForeground("Hardware");
    public string HistoryNavForeground => NavForeground("History");
    public string SettingsNavForeground => NavForeground("Settings");
    public ObservableCollection<DriverInformation> DriverInventory { get; } = new();
    public ObservableCollection<DriverInformation> FilteredDriverInventory { get; } = new();
    public string DriverStatus { get => _driverStatus; private set => SetProperty(ref _driverStatus, value); }
    public string DriverSearchText { get => _driverSearchText; set { if (SetProperty(ref _driverSearchText, value)) ApplyDriverFilter(); } }
    public string DriverCategoryFilter { get => _driverCategoryFilter; set { if (SetProperty(ref _driverCategoryFilter, value)) ApplyDriverFilter(); } }
    public IReadOnlyList<string> DriverCategories { get; } = new[] { "All drivers", "Display adapters", "Audio", "Network", "Storage", "System devices" };
    public DriverInformation? SelectedDriver { get => _selectedDriver; set => SetProperty(ref _selectedDriver, value); }
    public ICommand ScanDriverUpdatesCommand { get; }
    public ObservableCollection<DriverUpdateRow> DriverUpdates { get; } = new();
    public bool IsScanningDriverUpdates { get => _isScanningDriverUpdates; private set => SetProperty(ref _isScanningDriverUpdates, value); }
    public string DriverUpdateStatus { get => _driverUpdateStatus; private set => SetProperty(ref _driverUpdateStatus, value); }
    public string LastDriverUpdateScan => _lastDriverUpdateScan?.LocalDateTime.ToString("g") ?? "No successful scan";
    public string DriverUpdateCount => _lastDriverUpdateScan.HasValue ? DriverUpdates.Count.ToString() : "—";
    public int DriversWithoutProblems => DriverInventory.Count - DriverProblemCount;
    public double DriverHealthPercent => DriverInventory.Count == 0 ? 0 : 100d * DriversWithoutProblems / DriverInventory.Count;
    public string DriverHealthText => DriverInventory.Count == 0 ? "—" : $"{DriverHealthPercent:0}%";
    public string DriverHealthSummary => DriverInventory.Count == 0 ? "Inventory unavailable" :
        DriverProblemCount == 0 ? "No device problems reported" : "Device problems reported by Windows";

    public sealed record DriverUpdateRow(string Title, string Size, string State);

    public int DriverProblemCount => DriverInventory.Count(driver => driver.HasProblem);
    public int DriverKnownMetadataCount => DriverInventory.Count(driver => !string.IsNullOrWhiteSpace(driver.Version));
    public bool IsCollectingDrivers { get => _isCollectingDrivers; private set => SetProperty(ref _isCollectingDrivers, value); }
    public string ReportStatus { get => _reportStatus; private set => SetProperty(ref _reportStatus, value); }
    public string DataDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PCGuardian");
    public string AdminStatus => "Administrator mode is enabled at startup.";
    public double CpuUsageValue => LatestPerformanceSample?.CpuUsagePercent ?? 0;
    public double MemoryUsageValue => LatestPerformanceSample?.MemoryUsagePercent ?? 0;
    public double DiskUsageValue => LatestPerformanceSample?.DiskActivePercent ?? 0;
    public double GpuUsageValue => LatestPerformanceSample?.GpuUsagePercent ?? 0;
    public string LastDiagnosticScan => _lastDiagnosticScan?.LocalDateTime.ToString("g") ?? "Never scanned";
    public bool HasScanWarnings => WarningFindingsCount > 0 || CriticalFindingsCount > 0;
    public bool HasCleanScan => _hasCompletedDiagnostics && !HasScanWarnings;
    public string MemoryUsageDetail => _snapshot is not null && LatestPerformanceSample?.AvailableMemoryBytes is double available
        ? $"{FormatBytes((ulong)Math.Max(0, _snapshot.Memory.TotalBytes - available))} / {FormatBytes(_snapshot.Memory.TotalBytes)}"
        : "Capacity unavailable";
    public string GraphicsMemoryDetail => _snapshot?.Gpus.Select(gpu => (double?)gpu.AdapterMemoryBytes).Max() is double bytes && bytes > 0
        ? $"{FormatBytes((ulong)bytes)} VRAM"
        : "VRAM unavailable";
    public string HealthStatus => !_hasCompletedDiagnostics ? "Not scanned" : DiagnosticFindings.Any(x => x.Severity is FindingSeverity.Critical or FindingSeverity.High) ? "Needs attention" : "Good";
    public string HealthSummary => !_hasCompletedDiagnostics ? "Run diagnostics to assess Windows health." : $"{DiagnosticFindings.Count} finding(s) from the latest {(_lastScanWasQuick ? "quick" : "full")} scan.";
    public int CriticalFindingsCount => DiagnosticFindings.Count(x => x.Severity == FindingSeverity.Critical);
    public IEnumerable<DiagnosticCategorySummary> DiagnosticCategories => DiagnosticFindings
        .GroupBy(finding => finding.Category)
        .OrderByDescending(group => group.Count())
        .ThenBy(group => group.Key)
        .Select(group => new DiagnosticCategorySummary(group.Key, group.Count()));

    public sealed record DiagnosticCategorySummary(string Name, int Count);

    public int HighFindingsCount => DiagnosticFindings.Count(x => x.Severity == FindingSeverity.High);
    public int MediumFindingsCount => DiagnosticFindings.Count(x => x.Severity == FindingSeverity.Medium);
    public int LowFindingsCount => DiagnosticFindings.Count(x => x.Severity == FindingSeverity.Low);
    public int WarningFindingsCount => DiagnosticFindings.Count(x => x.Severity is FindingSeverity.High or FindingSeverity.Medium or FindingSeverity.Low);
    public int InformationalFindingsCount => DiagnosticFindings.Count(x => x.Severity == FindingSeverity.Informational);
    public string HealthScoreText => !_hasCompletedDiagnostics ? "Not scored" : $"{HealthScoreValue}/100";
    public int HealthScoreValue => !_hasCompletedDiagnostics ? 0 : Math.Max(0, 100 - (CriticalFindingsCount * 35) - (DiagnosticFindings.Count(x => x.Severity == FindingSeverity.High) * 20) - (DiagnosticFindings.Count(x => x.Severity == FindingSeverity.Medium) * 10) - (DiagnosticFindings.Count(x => x.Severity == FindingSeverity.Low) * 3));
    public string DiagnosticStateText => IsDiagnosing ? "Scanning Windows event logs, devices and storage…" : !_hasCompletedDiagnostics ? "Run a diagnostic scan to collect evidence." : DiagnosticFindings.Count == 0 ? "Scan completed with no findings." : $"{DiagnosticFindings.Count} finding(s) collected from Windows.";

    public async Task RefreshAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        ErrorText = string.Empty;
        StatusText = "Collecting genuine Windows system information…";
        try
        {
            await _snapshotStore.InitializeAsync();
            _snapshot = await _collector.CollectAsync();
            await _snapshotStore.SaveAsync(_snapshot);
            foreach (var property in new[] { nameof(OperatingSystem), nameof(HasSystemSnapshot), nameof(WindowsEdition), nameof(WindowsVersion), nameof(LastBoot), nameof(HardwareInfoRows), nameof(SystemInfoRows), nameof(CpuName), nameof(CpuDetails), nameof(MemoryDetails), nameof(MemoryUsageDetail), nameof(GraphicsMemoryDetail), nameof(GpuDetails), nameof(StorageDetails), nameof(LastUpdated), nameof(IssuesDetails) }) Notify(property);
            StatusText = _snapshot.Issues.Count == 0 ? "System information collected successfully." : "System information collected with reported limitations.";
            _logger.Information("System snapshot collected. Issues: {IssueCount}", _snapshot.Issues.Count);
        }
        catch (Exception ex)
        {
            ErrorText = "The system scan failed. See the local log for details.";
            StatusText = "Collection failed.";
            _logger.Error(ex, "System snapshot collection failed");
        }
        finally { IsBusy = false; }
    }

    private async Task NavigateAsync(string section)
    {
        CurrentSection = section;
        if (section == "Repair")
            await RefreshRepairHistoryAsync();
        if (section == "History")
            await RefreshHistoryAsync();
    }

    private async Task RefreshRepairHistoryAsync()
    {
        await _repairHistoryGate.WaitAsync();
        try
        {
            var records = await _snapshotStore.GetRecentRepairsAsync(50);
            _repairHistory = records.Select(record => new RepairActivityRow(
                RepairOperations.FirstOrDefault(operation => operation.Id == record.OperationId)?.Name ?? record.OperationId,
                record.Timestamp, record.Status, record.Details)).ToArray();
            _repairHistoryStatus = records.Count == 0 ? "No repair operations have been recorded." : "Showing up to 50 recorded operations.";
            Notify(nameof(RepairHistory));
            Notify(nameof(RecentRepairActivity));
            Notify(nameof(RecentRepairSuccessCount));
        }
        catch (Exception ex)
        {
            _repairHistoryStatus = "Repair history could not be refreshed. See the local log for details.";
            _logger.Warning(ex, "Reading repair history failed");
        }
        finally
        {
            Notify(nameof(RepairHistoryStatus));
            _repairHistoryGate.Release();
        }
    }

    public async Task RefreshDriversAsync()
    {
        if (IsCollectingDrivers) return;
        IsCollectingDrivers = true;
        DriverStatus = "Reading installed Windows driver inventory...";
        try
        {
            var drivers = await _driverInventoryCollector.CollectAsync();
            DriverInventory.Clear();
            foreach (var driver in drivers) DriverInventory.Add(driver);
            ApplyDriverFilter();
            DriverStatus = $"{drivers.Count} installed driver record(s) collected from Windows.";
            _logger.Information("Driver inventory collected. Records: {Count}", drivers.Count);
        }
        catch (Exception ex)
        {
            DriverStatus = "Driver inventory failed. See the local log for details.";
            _logger.Error(ex, "Driver inventory collection failed");
        }
        finally { IsCollectingDrivers = false; }
    }

    private async Task ScanDriverUpdatesAsync()
    {
        if (IsScanningDriverUpdates) return;
        IsScanningDriverUpdates = true;
        DriverUpdateStatus = "Searching Windows Update for applicable driver packages…";
        try
        {
            var offers = await _driverUpdateScanner.ScanAsync();
            DriverUpdates.Clear();
            foreach (var offer in offers)
            {
                DriverUpdates.Add(new DriverUpdateRow(
                    offer.Title,
                    offer.MaximumDownloadBytes > 0 ? $"Up to {offer.MaximumDownloadBytes / 1048576m:0.#} MiB" : "Size unavailable",
                    offer.IsDownloaded ? "Downloaded" : "Available"));
            }
            _lastDriverUpdateScan = DateTimeOffset.Now;
            await RecordHistoryAsync("Driver scan", "Completed", $"{offers.Count} applicable Windows Update package(s).");
            Notify(nameof(LastDriverUpdateScan));
            Notify(nameof(DriverUpdateCount));
            DriverUpdateStatus = offers.Count == 0
                ? "Windows Update returned no applicable driver packages."
                : $"{offers.Count} applicable package(s) reported by Windows Update.";
        }
        catch (Exception ex)
        {
            DriverUpdateStatus = _lastDriverUpdateScan.HasValue
                ? "Scan failed. Showing results from the last successful scan."
                : "Windows Update could not complete the scan. See the local log for details.";
            _logger.Warning(ex, "Windows driver update search failed");
        }
        finally { IsScanningDriverUpdates = false; }
    }

    private async Task ExportReportAsync()
    {
        try
        {
            var reportDirectory = ReportsDirectory;
            Directory.CreateDirectory(reportDirectory);
            var reportPath = Path.Combine(reportDirectory, $"pcguardian-report-{DateTime.Now:yyyyMMdd-HHmmss-fff}.txt");
            var lines = new List<string> { "PC Guardian report", $"Generated: {DateTimeOffset.Now}", "", CreateSystemInfoSummary(), "", "Diagnostics:" };
            lines.AddRange(DiagnosticFindings.Select(item => $"- [{item.Severity}] {item.Description} | {item.Evidence}"));
            lines.Add("\nRecent performance samples:");
            lines.AddRange(PerformanceHistory.Take(60).Select(item => $"- {item.Timestamp.LocalDateTime:G}: CPU {item.CpuUsagePercent:0.0}%, RAM {item.MemoryUsagePercent:0.0}%, Disk {item.DiskActivePercent:0.0}%"));
            await File.WriteAllLinesAsync(reportPath, lines);
            ReportStatus = $"Report exported: {reportPath}";
        }
        catch (Exception ex) { ReportStatus = $"Report export failed: {ex.Message}"; }
    }

    private void NotifySectionVisibility()
    {
        foreach (var property in new[] { nameof(IsDashboardVisible), nameof(IsDiagnosticsVisible), nameof(IsDriversVisible), nameof(IsRepairVisible), nameof(IsPerformanceVisible), nameof(IsHardwareVisible), nameof(IsHistoryVisible), nameof(IsSettingsVisible), nameof(DashboardNavBackground), nameof(DiagnosticsNavBackground), nameof(DriversNavBackground), nameof(RepairNavBackground), nameof(PerformanceNavBackground), nameof(HardwareNavBackground), nameof(HistoryNavBackground), nameof(SettingsNavBackground), nameof(DashboardNavForeground), nameof(DiagnosticsNavForeground), nameof(DriversNavForeground), nameof(RepairNavForeground), nameof(PerformanceNavForeground), nameof(HardwareNavForeground), nameof(HistoryNavForeground), nameof(SettingsNavForeground) }) Notify(property);
    }

    private Visibility SectionVisibility(string section) => CurrentSection == section ? Visibility.Visible : Visibility.Collapsed;
    private string NavBackground(string section) => CurrentSection == section ? AccentColors[_preferences.Accent] : "Transparent";
    private string NavForeground(string section) => CurrentSection == section ? "White" : "#667085";

    public Task StartMonitoringAsync() => _monitoringTask ??= MonitorAsync();

    private async Task MonitorAsync()
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(_preferences.SamplingSeconds));
        _monitorTimer = timer;
        try
        {
            while (await timer.WaitForNextTickAsync(_monitorCancellation.Token))
            {
                if (!IsMonitoringEnabled) continue;
                try
                {
                    var sample = await _performanceCollector.CollectAsync(_monitorCancellation.Token);
                    if (!IsMonitoringEnabled) continue;
                    if (_preferences.SavePerformanceHistory)
                    {
                        try { await _snapshotStore.SavePerformanceSampleAsync(sample, _monitorCancellation.Token); }
                        catch (Exception ex) when (ex is not OperationCanceledException) { _logger.Warning(ex, "Saving a performance sample failed"); }
                    }
                    PerformanceHistory.Insert(0, sample);
                    while (PerformanceHistory.Count > 60) PerformanceHistory.RemoveAt(PerformanceHistory.Count - 1);
                    foreach (var property in new[] { nameof(LatestPerformanceSample), nameof(CpuUsageText), nameof(MemoryUsageText), nameof(MemoryUsageDetail), nameof(DiskUsageText), nameof(GpuUsageText), nameof(BatteryText), nameof(MonitoringStatus), nameof(CpuUsageValue), nameof(MemoryUsageValue), nameof(DiskUsageValue), nameof(GpuUsageValue) }) Notify(property);
                }
                catch (Exception ex) when (ex is not OperationCanceledException) { _logger.Warning(ex, "Live performance sample failed"); }
            }
        }
        catch (OperationCanceledException) when (_monitorCancellation.IsCancellationRequested) { }
        finally { _monitorTimer = null; }
    }

    private IReadOnlyList<DiagnosticCheck> CurrentDiagnosticChecks => _quickDiagnosticScan ? DiagnosticScan.QuickChecks : DiagnosticScan.FullChecks;
    public double DiagnosticProgress => 100.0 * _completedDiagnosticChecks / CurrentDiagnosticChecks.Count;
    public string DiagnosticProgressLabel => $"{_completedDiagnosticChecks} of {CurrentDiagnosticChecks.Count} checks run";
    public string DiagnosticActivity => _diagnosticActivity;
    public string DiagnosticError => _diagnosticError;
    public string DiagnosticBannerTitle => IsDiagnosing
        ? (_quickDiagnosticScan ? "Running quick scan" : "Running full scan")
        : _diagnosticActivity;
    public IEnumerable<DiagnosticCheckRow> DiagnosticCheckRows => CurrentDiagnosticChecks.Select((check, index) => new DiagnosticCheckRow(
        check switch
        {
            DiagnosticCheck.SystemEvents => "System event log",
            DiagnosticCheck.ApplicationEvents => "Application event log",
            DiagnosticCheck.Devices => "Plug and Play devices",
            DiagnosticCheck.Storage => "Storage space",
            _ => check.ToString()
        },
        index < _completedDiagnosticChecks ? "Reviewed" : IsDiagnosing && index == _completedDiagnosticChecks ? "Scanning…" : "Pending",
        index < _completedDiagnosticChecks ? 100 : 0));

    public sealed record DiagnosticCheckRow(string Name, string Status, int Progress);

    private void NotifyDiagnosticProgress()
    {
        Notify(nameof(DiagnosticProgress));
        Notify(nameof(DiagnosticProgressLabel));
        Notify(nameof(DiagnosticCheckRows));
        Notify(nameof(DiagnosticBannerTitle));
        Notify(nameof(DiagnosticActivity));
        Notify(nameof(DiagnosticError));
    }

    public async Task ScanDiagnosticsAsync(bool quick = false)
    {
        if (IsDiagnosing) return;
        _diagnosticError = string.Empty;
        _quickDiagnosticScan = quick;
        _completedDiagnosticChecks = 0;
        IsDiagnosing = true;
        var scanName = quick ? "Quick scan" : "Full scan";
        _diagnosticActivity = $"{scanName} started.";
        NotifyDiagnosticProgress();
        Notify(nameof(DiagnosticStatus));
        Notify(nameof(DiagnosticStateText));
        Notify(nameof(IsDiagnosticEmpty));
        try
        {
            var progress = new Progress<int>(count =>
            {
                if (!IsDiagnosing || count <= _completedDiagnosticChecks) return;
                _completedDiagnosticChecks = count;
                NotifyDiagnosticProgress();
            });
            var findings = await _diagnosticScanner.ScanAsync(quick: quick, completedChecks: progress);
            _completedDiagnosticChecks = CurrentDiagnosticChecks.Count;
            _lastScanWasQuick = quick;
            _diagnosticActivity = $"{scanName} completed · {findings.Count} findings.";
            DiagnosticFindings.Clear();
            foreach (var finding in findings) DiagnosticFindings.Add(finding);
            _hasCompletedDiagnostics = true;
            _lastDiagnosticScan = DateTimeOffset.Now;
            foreach (var property in new[] { nameof(HealthStatus), nameof(HasCleanScan), nameof(HasScanWarnings), nameof(LastDiagnosticScan), nameof(HealthSummary), nameof(DiagnosticCategories), nameof(CriticalFindingsCount), nameof(HighFindingsCount), nameof(MediumFindingsCount), nameof(LowFindingsCount), nameof(WarningFindingsCount), nameof(InformationalFindingsCount), nameof(HealthScoreText), nameof(HealthScoreValue), nameof(DiagnosticStateText), nameof(IsDiagnosticEmpty) }) Notify(property);
            StatusText = findings.Count == 0 ? "Diagnostics completed with no findings." : $"Diagnostics completed: {findings.Count} finding(s) require review.";
            try
            {
                await _snapshotStore.SaveDiagnosticFindingsAsync(findings);
                await RecordHistoryAsync("Diagnostics", "Completed", _diagnosticActivity);
            }
            catch (Exception ex)
            {
                _diagnosticError = "The scan completed, but its findings could not be saved locally.";
                _logger.Error(ex, "Saving diagnostic findings failed");
            }
            _logger.Information("Diagnostic scan completed. Findings: {FindingCount}", findings.Count);
        }
        catch (Exception ex)
        {
            _diagnosticActivity = $"{scanName} failed.";
            _diagnosticError = "The diagnostic scan failed. See the local log for details.";
            await RecordHistoryAsync("Diagnostics", "Failed", _diagnosticActivity);
            _logger.Error(ex, "Diagnostic scan failed");
        }
        finally
        {
            IsDiagnosing = false;
            NotifyDiagnosticProgress();
            Notify(nameof(DiagnosticStatus));
            Notify(nameof(DiagnosticStateText));
            Notify(nameof(IsDiagnosticEmpty));
        }
    }

    public Task RunRepairAsync(RepairOperationDefinition operation) => RunRepairSequenceAsync([operation]);

    private async Task RunRepairSequenceAsync(IEnumerable<RepairOperationDefinition> operations)
    {
        if (IsRepairing) return;
        IsRepairing = true;
        ErrorText = string.Empty;
        try
        {
            foreach (var operation in operations)
            {
                if (!await ExecuteReviewedRepairAsync(operation)) break;
            }
        }
        finally
        {
            IsRepairing = false;
            RepairProgress = string.Empty;
        }
    }

    private async Task<bool> ExecuteReviewedRepairAsync(RepairOperationDefinition operation)
    {
        RepairDetails = string.Empty;
        RepairProgress = "Waiting for confirmation…";
        try
        {
            if (!await _repairApprovalService.ConfirmAsync(operation))
            {
                RepairStatus = $"Cancelled: {operation.Name} was not approved.";
                return false;
            }

            RepairStatus = $"Running {operation.Name}…";
            RepairProgress = operation.Permission == PermissionRequirement.Administrator
                ? "Waiting for Windows approval or command output…"
                : "Waiting for Windows command output…";

            var result = await _repairEngine.ExecuteAsync(new RepairExecutionRequest(operation.Id, true));
            RepairStatus = result.Started
                ? $"{operation.Name}: {(result.Succeeded ? "completed successfully" : operation.IsDiagnosticOnly ? "completed with findings" : "failed")}. Exit code: {result.ExitCode?.ToString() ?? "none"}. {result.Message}"
                : $"{operation.Name} was not started: {result.Message}";
            RepairDetails = FormatRepairDetails(result);
            RepairProgress = "Saving the recorded result…";
            try
            {
                await _snapshotStore.SaveRepairOperationAsync(result);
                await RefreshRepairHistoryAsync();
            }
            catch (Exception ex)
            {
                ErrorText = "The operation returned a result, but it could not be saved locally.";
                _logger.Error(ex, "Saving repair result failed for {OperationId}", operation.Id);
            }
            return result.Started && result.Succeeded;
        }
        catch (Exception ex)
        {
            RepairStatus = $"{operation.Name} failed before completion.";
            RepairDetails = ex.Message;
            ErrorText = "The operation failed. See the local log for details.";
            _logger.Error(ex, "Repair operation {OperationId} failed", operation.Id);
            return false;
        }
    }

    public async ValueTask DisposeAsync()
    {
        _monitorCancellation.Cancel();
        if (_monitoringTask is not null) await _monitoringTask;
        if (_performanceCollector is IDisposable disposable) disposable.Dispose();
        await _snapshotStore.DisposeAsync();
        _monitorCancellation.Dispose();
    }

    private void ApplyDriverFilter()
    {
        var query = DriverSearchText.Trim();
        var drivers = string.IsNullOrWhiteSpace(query)
            ? DriverInventory
            : DriverInventory.Where(driver =>
                driver.DeviceName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                driver.Manufacturer.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                driver.Version.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                (driver.InfName?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (driver.DeviceId?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false));
        if (DriverCategoryFilter != "All drivers")
        {
            var categoryTerms = DriverCategoryFilter switch
            {
                "Display adapters" => new[] { "display", "graphics", "video", "radeon", "nvidia", "intel" },
                "Audio" => new[] { "audio", "sound", "speaker", "realtek" },
                "Network" => new[] { "network", "ethernet", "wireless", "wi-fi", "bluetooth" },
                "Storage" => new[] { "storage", "disk", "nvme", "sata" },
                "System devices" => new[] { "acpi", "system", "processor", "chipset" },
                _ => Array.Empty<string>()
            };
            if (categoryTerms.Length > 0) drivers = drivers.Where(driver => categoryTerms.Any(term => driver.DeviceName.Contains(term, StringComparison.OrdinalIgnoreCase)));
        }
        FilteredDriverInventory.Clear();
        foreach (var driver in drivers) FilteredDriverInventory.Add(driver);
        Notify(nameof(DriverProblemCount));
        Notify(nameof(DriversWithoutProblems));
        Notify(nameof(DriverHealthPercent));
        Notify(nameof(DriverHealthText));
        Notify(nameof(DriverHealthSummary));
        Notify(nameof(DriverKnownMetadataCount));
    }

    private static string FormatBytes(ulong? bytes)
    {
        if (bytes is null or 0) return "Unavailable";
        var units = new[] { "B", "KB", "MB", "GB", "TB" };
        var value = (double)bytes.Value;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1) { value /= 1024; unit++; }
        return $"{value:0.##} {units[unit]}";
    }

    private static string FormatBytes(long bytes) => bytes <= 0 ? "Unavailable" : FormatBytes((ulong)bytes);
    private static string FormatPercent(double? value) => value is double percent ? $"{percent:0.0}%" : "Unavailable";

    private static string FormatRepairDetails(RepairExecutionResult result)
    {
        var output = string.IsNullOrWhiteSpace(result.StandardOutput) ? "(no standard output)" : result.StandardOutput.Trim();
        var error = string.IsNullOrWhiteSpace(result.StandardError) ? "(no standard error)" : result.StandardError.Trim();
        return $"Output:\n{output}\n\nErrors:\n{error}";
    }
}
