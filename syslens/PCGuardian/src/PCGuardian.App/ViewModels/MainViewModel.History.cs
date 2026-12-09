using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Input;
using MigraDoc.DocumentObjectModel;
using MigraDoc.Rendering;
using PCGuardian.Core.Models;

namespace PCGuardian.App.ViewModels;

public sealed partial class MainViewModel
{
    private IReadOnlyList<PerformanceSample> _savedHistorySamples = [];
    private IReadOnlyList<HistoryActivity> _activityTimeline = [];
    private IReadOnlyList<GeneratedReport> _generatedReports = [];
    private IReadOnlyList<PerformanceSample> _historyChartSamples = [];
    private int _historyRangeMinutes = 60;
    private string _historyStatus = "Loading saved history…";
    private string _historyExportStatus = string.Empty;
    private bool _isLoadingHistory;

    public ICommand RefreshHistoryCommand { get; }
    public ICommand GenerateHistoryReportCommand { get; }
    public ICommand ExportHistoryCommand { get; }
    public IReadOnlyList<HistoryActivity> ActivityTimeline => _activityTimeline;
    public IEnumerable<HistoryActivity> RecentActivity => ActivityTimeline.Take(6);
    public IReadOnlyList<PerformanceSample> HistoryChartSamples => _historyChartSamples;
    public IReadOnlyList<GeneratedReport> GeneratedReports => _generatedReports;
    public string HistoryStatus { get => _historyStatus; private set => SetProperty(ref _historyStatus, value); }
    public string HistoryExportStatus { get => _historyExportStatus; private set => SetProperty(ref _historyExportStatus, value); }
    public bool IsLoadingHistory { get => _isLoadingHistory; private set => SetProperty(ref _isLoadingHistory, value); }
    public string ActivityStatus => ActivityTimeline.Count == 0 ? "No activity recorded in the last seven days." : $"{ActivityTimeline.Count} recorded entries";
    public string GeneratedReportsStatus => GeneratedReports.Count == 0 ? "No reports generated yet." : $"{GeneratedReports.Count} recent files";
    public string HistorySampleStatus => HistoryChartSamples.Count == 0
        ? "No saved samples in this range."
        : $"Recorded through {HistoryChartSamples[0].Timestamp.LocalDateTime:g} · chart summarizes saved samples";
    public sealed record GeneratedReport(string Name, string Path, DateTime Modified);
    public sealed record HistoryRange(string Label, int Minutes);
    public IReadOnlyList<HistoryRange> HistoryRanges { get; } = [new("Last 5 min", 5), new("Last 15 min", 15), new("Last 1 hour", 60)];

    public int HistoryRangeMinutes
    {
        get => _historyRangeMinutes;
        set
        {
            if (SetProperty(ref _historyRangeMinutes, value))
                UpdateHistoryChart();
        }
    }

    private async Task RecordHistoryAsync(string category, string status, string description)
    {
        try { await _snapshotStore.SaveActivityAsync(new HistoryActivity(DateTimeOffset.Now, category, status, description)); }
        catch (Exception ex) { _logger.Warning(ex, "Saving {Category} activity failed", category); }
    }

    private async Task RefreshHistoryAsync()
    {
        if (IsLoadingHistory) return;
        IsLoadingHistory = true;
        HistoryStatus = "Loading saved history…";
        try
        {
            var activityTask = _snapshotStore.GetRecentActivityAsync(250);
            var snapshotsTask = _snapshotStore.GetRecentAsync(50);
            var samplesTask = _snapshotStore.GetRecentPerformanceSamplesAsync(3700);
            await Task.WhenAll(activityTask, snapshotsTask, samplesTask, RefreshRepairHistoryAsync());
            _activityTimeline = (await activityTask)
                .Concat((await snapshotsTask).Select(snapshot => new HistoryActivity(snapshot.Timestamp, "System snapshot",
                    snapshot.Issues.Count == 0 ? "Collected" : "Collected with notes", snapshot.OperatingSystem.Caption)))
                .Concat(RepairHistory.Select(repair => new HistoryActivity(repair.Timestamp, "Repair Center", repair.Status, repair.Name)))
                .Where(entry => entry.Timestamp >= DateTimeOffset.Now.AddDays(-7))
                .OrderByDescending(entry => entry.Timestamp).ToArray();
            _savedHistorySamples = await samplesTask;
            Notify(nameof(ActivityTimeline));
            Notify(nameof(RecentActivity));
            Notify(nameof(ActivityStatus));
            UpdateHistoryChart();
            RefreshGeneratedReports();
            HistoryStatus = string.Empty;
        }
        catch (Exception ex)
        {
            HistoryStatus = "Saved history could not be refreshed. See the local log for details.";
            _logger.Warning(ex, "Loading history and reports failed");
        }
        finally { IsLoadingHistory = false; }
    }

    private IEnumerable<PerformanceSample> SelectedHistorySamples() =>
        _savedHistorySamples.Where(sample => sample.Timestamp >= DateTimeOffset.Now.AddMinutes(-HistoryRangeMinutes))
            .OrderByDescending(sample => sample.Timestamp);

    private void UpdateHistoryChart()
    {
        var bucketSeconds = Math.Max(1, HistoryRangeMinutes * 60 / 110);
        _historyChartSamples = SelectedHistorySamples().GroupBy(sample => sample.Timestamp.ToUnixTimeSeconds() / bucketSeconds)
            .Select(bucket => new PerformanceSample(bucket.First().Timestamp,
                bucket.Average(sample => sample.CpuUsagePercent), bucket.Average(sample => sample.MemoryUsagePercent),
                null, bucket.Average(sample => sample.DiskActivePercent), bucket.Average(sample => sample.GpuUsagePercent), null, []))
            .ToArray();
        Notify(nameof(HistoryChartSamples));
        Notify(nameof(HistorySampleStatus));
    }

    private void RefreshGeneratedReports()
    {
        _generatedReports = Directory.Exists(ReportsDirectory)
            ? new DirectoryInfo(ReportsDirectory).EnumerateFiles("pcguardian-*")
                .Where(file => file.Extension is ".pdf" or ".txt" or ".csv")
                .OrderByDescending(file => file.LastWriteTime).Take(50)
                .Select(file => new GeneratedReport(file.Name, file.FullName, file.LastWriteTime)).ToArray()
            : [];
        Notify(nameof(GeneratedReports));
        Notify(nameof(GeneratedReportsStatus));
    }

    private string NewHistoryExportPath(string category, string extension)
    {
        Directory.CreateDirectory(ReportsDirectory);
        return Path.Combine(ReportsDirectory, $"pcguardian-{category}-{DateTime.Now:yyyyMMdd-HHmmss-fff}.{extension}");
    }

    private async Task ExportHistoryAsync()
    {
        try
        {
            var file = NewHistoryExportPath("activity", "csv");
            var lines = ActivityTimeline.Select(item => string.Join(",",
                CsvCell(item.Timestamp.ToString("O")), CsvCell(item.Category), CsvCell(item.Status), CsvCell(item.Description)));
            await File.WriteAllLinesAsync(file, lines.Prepend("Timestamp,Category,Status,Description"), new UTF8Encoding(true));
            RefreshGeneratedReports();
            HistoryExportStatus = $"Activity exported to {file}";
        }
        catch (Exception ex)
        {
            HistoryExportStatus = "Activity export failed. See the local log for details.";
            _logger.Warning(ex, "Exporting history failed");
        }
    }

    private static string CsvCell(string text)
    {
        var value = text.TrimStart();
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@')
            text = "'" + text;
        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }

    private async Task GenerateHistoryReportAsync(string kind)
    {
        HistoryExportStatus = "Generating PDF…";
        try
        {
            var content = kind switch
            {
                "System" => CreateSystemInfoSummary().Split(Environment.NewLine),
                "Diagnostics" => (await _snapshotStore.GetRecentDiagnosticFindingsAsync(250))
                    .Select(item => $"{item.Timestamp.LocalDateTime:g} · {item.Severity} · {item.Category}\n{item.Description}\n{item.Evidence}").ToArray(),
                "Performance" => SelectedHistorySamples().Reverse().Select(sample =>
                    $"{sample.Timestamp.LocalDateTime:G} · CPU {ReportPercent(sample.CpuUsagePercent)} · RAM {ReportPercent(sample.MemoryUsagePercent)} · Disk {ReportPercent(sample.DiskActivePercent)} · GPU {ReportPercent(sample.GpuUsagePercent)}").ToArray(),
                "Repair" => RepairHistory.Select(item => $"{item.Timestamp.LocalDateTime:g} · {item.Name} · {item.Status}\n{item.Details}").ToArray(),
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            };
            var path = NewHistoryExportPath(kind.ToLowerInvariant(), "pdf");
            await Task.Run(() => WriteHistoryPdf(path, kind, content));
            RefreshGeneratedReports();
            HistoryExportStatus = $"PDF generated at {path}";
        }
        catch (Exception ex)
        {
            HistoryExportStatus = "PDF generation failed. See the local log for details.";
            _logger.Warning(ex, "Generating {ReportKind} report failed", kind);
        }
    }

    private static string ReportPercent(double? percent) => percent?.ToString("0.0", CultureInfo.CurrentCulture) is { } value ? value + "%" : "Unavailable";

    private static void WriteHistoryPdf(string path, string kind, IReadOnlyCollection<string> content)
    {
        var document = new Document();
        document.Info.Title = $"PC Guardian · {kind} Report";
        document.Styles[StyleNames.Normal]!.Font.Name = "Segoe UI";
        var section = document.AddSection();
        section.AddParagraph(document.Info.Title, StyleNames.Heading1);
        section.AddParagraph($"Generated {DateTime.Now:g}");
        if (content.Count == 0)
            section.AddParagraph("No records available for this report.");
        foreach (var entry in content)
        {
            var paragraph = section.AddParagraph();
            paragraph.Format.SpaceBefore = Unit.FromPoint(5);
            foreach (var line in entry.ReplaceLineEndings("\n").Split('\n'))
            {
                if (paragraph.Elements.Count > 0) paragraph.AddLineBreak();
                paragraph.AddText(line);
            }
        }
        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        using var pdf = renderer.PdfDocument;
        pdf.Save(path);
    }
}
