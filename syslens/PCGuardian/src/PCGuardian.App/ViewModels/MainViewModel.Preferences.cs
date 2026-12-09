using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace PCGuardian.App.ViewModels;

public sealed partial class MainViewModel
{
    private AppPreferences _preferences = new();
    private AppPreferences _draftPreferences = new();
    private string _preferencesStatus = string.Empty;
    private Task? _monitoringTask;
    private PeriodicTimer? _monitorTimer;
    private static readonly IReadOnlyDictionary<string, string> AccentColors = new Dictionary<string, string>
    {
        ["Violet"] = "#6240DB",
        ["Blue"] = "#205ABA",
        ["Teal"] = "#00756E",
        ["Green"] = "#207744",
        ["Amber"] = "#915009"
    };

    public ICommand SavePreferencesCommand { get; }
    public ICommand ResetPreferencesCommand { get; }
    public ICommand RunPreferredDiagnosticsCommand { get; }
    public IReadOnlyList<int> SamplingIntervals { get; } = [1, 2, 5, 10];
    public IReadOnlyList<string> AccentOptions => AccentColors.Keys.ToArray();
    public string PreferencesStatus { get => _preferencesStatus; private set => SetProperty(ref _preferencesStatus, value); }
    public bool PreferencesChanged => _draftPreferences != _preferences;
    public bool IsMonitoringEnabled => _preferences.LiveMonitoring;
    public bool RunQuickScanAtLaunch => _preferences.QuickScanAtLaunch;
    public string MonitoringHeading => IsMonitoringEnabled ? "Monitoring enabled" : "Monitoring paused";
    public string AutoScanSummary => RunQuickScanAtLaunch ? "Quick scan at launch" : "Off";
    public string PreferencesSummary => PreferencesChanged ? "Unsaved changes" : "Preferences saved locally";
    public string ApplicationVersion => typeof(MainViewModel).Assembly.GetName().Version?.ToString(3) ?? "Unavailable";

    private string PreferencesFile => Path.Combine(DataDirectory, "preferences.json");
    private string DefaultReportsDirectory => Path.Combine(DataDirectory, "reports");
    private string ReportsDirectory => _preferences.ReportFolder ?? DefaultReportsDirectory;

    public bool PreferredMonitoring { get => _draftPreferences.LiveMonitoring; set => SetDraft(_draftPreferences with { LiveMonitoring = value }); }
    public int PreferredSamplingSeconds
    {
        get => _draftPreferences.SamplingSeconds;
        set
        {
            if (SamplingIntervals.Contains(value)) SetDraft(_draftPreferences with { SamplingSeconds = value });
        }
    }
    public bool PreferredSaveHistory { get => _draftPreferences.SavePerformanceHistory; set => SetDraft(_draftPreferences with { SavePerformanceHistory = value }); }
    public bool PreferQuickScan { get => _draftPreferences.PreferQuickScan; set => SetDraft(_draftPreferences with { PreferQuickScan = value }); }
    public bool PreferredQuickScanAtLaunch { get => _draftPreferences.QuickScanAtLaunch; set => SetDraft(_draftPreferences with { QuickScanAtLaunch = value }); }
    public string PreferredAccent
    {
        get => _draftPreferences.Accent;
        set
        {
            if (value is not null && AccentColors.ContainsKey(value)) SetDraft(_draftPreferences with { Accent = value });
        }
    }
    public string PreferredReportFolder
    {
        get => _draftPreferences.ReportFolder ?? DefaultReportsDirectory;
        set => SetDraft(_draftPreferences with { ReportFolder = value.Trim() });
    }

    private void SetDraft(AppPreferences preferences)
    {
        if (_draftPreferences == preferences) return;
        _draftPreferences = preferences;
        NotifyPreferences();
    }

    private void NotifyPreferences()
    {
        foreach (var name in new[] { nameof(PreferredMonitoring), nameof(PreferredSamplingSeconds), nameof(PreferredSaveHistory),
            nameof(PreferQuickScan), nameof(PreferredQuickScanAtLaunch), nameof(PreferredAccent), nameof(PreferredReportFolder),
            nameof(PreferencesChanged), nameof(PreferencesSummary), nameof(MonitoringHeading), nameof(IsMonitoringEnabled),
            nameof(MonitoringStatus), nameof(AutoScanSummary) })
            Notify(name);
    }

    public async Task LoadPreferencesAsync()
    {
        try
        {
            var settings = NormalizePreferences(await AppPreferences.LoadAsync(PreferencesFile));
            ApplyPreferences(settings);
        }
        catch (Exception ex)
        {
            PreferencesStatus = "Saved preferences could not be read. Defaults are in use.";
            _logger.Warning(ex, "Loading preferences failed");
        }
    }

    private async Task SavePreferencesAsync()
    {
        if (!PreferencesChanged) return;
        try
        {
            var pending = _draftPreferences;
            var settings = NormalizePreferences(pending);
            Directory.CreateDirectory(DataDirectory);
            await settings.SaveAsync(PreferencesFile);
            var latestDraft = _draftPreferences;
            ApplyPreferences(settings);
            if (latestDraft != pending) SetDraft(latestDraft);
            PreferencesStatus = PreferencesChanged ? "Preferences saved. Newer edits still need to be saved." : "Preferences saved.";
        }
        catch (Exception ex)
        {
            PreferencesStatus = $"Preferences could not be saved. {ex.Message}";
            _logger.Warning(ex, "Saving preferences failed");
        }
    }

    private AppPreferences NormalizePreferences(AppPreferences settings)
    {
        var folder = string.IsNullOrWhiteSpace(settings.ReportFolder) ? null : settings.ReportFolder.Trim();
        if (folder is not null)
        {
            if (!Path.IsPathFullyQualified(folder) || folder.StartsWith(@"\\", StringComparison.Ordinal))
                throw new ArgumentException("Choose an absolute folder on this PC.");
            folder = Path.GetFullPath(folder);
            if (string.Equals(folder, DefaultReportsDirectory, StringComparison.OrdinalIgnoreCase)) folder = null;
        }
        return settings with
        {
            SamplingSeconds = SamplingIntervals.Contains(settings.SamplingSeconds) ? settings.SamplingSeconds : 1,
            Accent = settings.Accent is not null && AccentColors.ContainsKey(settings.Accent) ? settings.Accent : "Violet",
            ReportFolder = folder
        };
    }

    private void ApplyPreferences(AppPreferences preferences)
    {
        _preferences = preferences;
        _draftPreferences = preferences;
        if (_monitorTimer is not null)
            _monitorTimer.Period = TimeSpan.FromSeconds(preferences.SamplingSeconds);
        if (Application.Current is { } app)
            app.Resources["PrimaryActionBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(AccentColors[preferences.Accent]));
        NotifyPreferences();
        NotifySectionVisibility();
    }

    private Task ResetPreferencesAsync()
    {
        SetDraft(new AppPreferences());
        PreferencesStatus = PreferencesChanged ? "Defaults selected. Save Changes to apply them." : "Default preferences are already in use.";
        return Task.CompletedTask;
    }
}
