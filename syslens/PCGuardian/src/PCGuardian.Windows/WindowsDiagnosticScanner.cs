using System.Diagnostics.Eventing.Reader;
using System.Management;
using PCGuardian.Core.Interfaces;
using PCGuardian.Core.Models;

namespace PCGuardian.Windows;

public sealed class WindowsDiagnosticScanner : IDiagnosticScanner
{
    public async Task<IReadOnlyList<DiagnosticFinding>> ScanAsync(CancellationToken cancellationToken = default,
        bool quick = false, IProgress<int>? completedChecks = null)
    {
        var checks = quick ? DiagnosticScan.QuickChecks : DiagnosticScan.FullChecks;
        return await Task.Run(() => ScanCore(checks, completedChecks, cancellationToken), cancellationToken);
    }

    private static IReadOnlyList<DiagnosticFinding> ScanCore(IReadOnlyList<DiagnosticCheck> checks,
        IProgress<int>? completedChecks, CancellationToken cancellationToken)
    {
        var findings = new List<DiagnosticFinding>();
        for (var index = 0; index < checks.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            switch (checks[index])
            {
                case DiagnosticCheck.SystemEvents: ScanEventLog("System", findings, cancellationToken); break;
                case DiagnosticCheck.ApplicationEvents: ScanEventLog("Application", findings, cancellationToken); break;
                case DiagnosticCheck.Devices: ScanPnPProblems(findings, cancellationToken); break;
                case DiagnosticCheck.Storage: ScanStorageSpace(findings, cancellationToken); break;
            }
            completedChecks?.Report(index + 1);
        }
        return findings.OrderByDescending(finding => finding.Severity).ThenByDescending(finding => finding.Timestamp).ToList();
    }

    private static void ScanEventLog(string logName, List<DiagnosticFinding> findings, CancellationToken cancellationToken)
    {
        try
        {
            var query = new EventLogQuery(logName, PathType.LogName, "*[System[(Level=1 or Level=2)]]")
            {
                ReverseDirection = true
            };
            using var reader = new EventLogReader(query);
            for (var index = 0; index < 50; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var record = reader.ReadEvent();
                if (record is null) break;
                var timestamp = record.TimeCreated.HasValue ? new DateTimeOffset(record.TimeCreated.Value) : DateTimeOffset.Now;
                var description = SafeDescription(record, logName);
                var severity = record.Level == 1 ? FindingSeverity.High : FindingSeverity.Medium;
                findings.Add(new DiagnosticFinding(
                    "Windows event log",
                    severity,
                    $"{logName} contains a recent {record.LevelDisplayName?.ToLowerInvariant() ?? "error"} event from {record.ProviderName ?? "unknown source"}.",
                    description,
                    FindingConfidence.Confirmed,
                    timestamp,
                    record.ProviderName,
                    record.Id.ToString()));
            }
        }
        catch (Exception ex) when (ex is EventLogException or UnauthorizedAccessException or InvalidOperationException)
        {
            findings.Add(new DiagnosticFinding("Windows event log", FindingSeverity.Informational, $"The {logName} log could not be fully read.", ex.Message, FindingConfidence.Confirmed, DateTimeOffset.Now, logName));
        }
    }

    private static string SafeDescription(EventRecord record, string logName)
    {
        try { return record.FormatDescription() ?? $"{logName} event {record.Id}."; }
        catch { return $"{logName} event {record.Id} from {record.ProviderName ?? "unknown source"}."; }
    }

    private static void ScanPnPProblems(List<DiagnosticFinding> findings, CancellationToken cancellationToken)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name, ConfigManagerErrorCode, PNPDeviceID, Status FROM Win32_PnPEntity WHERE ConfigManagerErrorCode IS NOT NULL AND ConfigManagerErrorCode <> 0");
            using var results = searcher.Get();
            foreach (var item in results.Cast<ManagementObject>())
            {
                cancellationToken.ThrowIfCancellationRequested();
                var code = Convert.ToInt32(item["ConfigManagerErrorCode"] ?? -1);
                var name = item["Name"]?.ToString() ?? "Unknown device";
                var deviceId = item["PNPDeviceID"]?.ToString() ?? "Unavailable";
                findings.Add(new DiagnosticFinding(
                    "Device Manager",
                    FindingSeverity.High,
                    $"Windows reports a problem code {code} for {name}.",
                    $"Device status: {item["Status"] ?? "Unavailable"}; PNPDeviceID: {deviceId}",
                    FindingConfidence.Confirmed,
                    DateTimeOffset.Now,
                    "Win32_PnPEntity",
                    code.ToString()));
            }
        }
        catch (Exception ex) when (ex is ManagementException or UnauthorizedAccessException or InvalidOperationException)
        {
            findings.Add(new DiagnosticFinding("Device Manager", FindingSeverity.Informational, "Device problem enumeration was unavailable.", ex.Message, FindingConfidence.Confirmed, DateTimeOffset.Now, "Win32_PnPEntity"));
        }
    }

    private static void ScanStorageSpace(List<DiagnosticFinding> findings, CancellationToken cancellationToken)
    {
        foreach (var drive in DriveInfo.GetDrives().Where(drive => drive.IsReady))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (drive.TotalSize <= 0) continue;
            var freePercent = drive.AvailableFreeSpace * 100d / drive.TotalSize;
            if (freePercent < 10)
            {
                findings.Add(new DiagnosticFinding(
                    "Storage",
                    freePercent < 5 ? FindingSeverity.High : FindingSeverity.Medium,
                    $"Drive {drive.Name} has low available storage.",
                    $"{freePercent:0.0}% free ({drive.AvailableFreeSpace / 1024d / 1024d / 1024d:0.##} GiB available of {drive.TotalSize / 1024d / 1024d / 1024d:0.##} GiB).",
                    FindingConfidence.Confirmed,
                    DateTimeOffset.Now,
                    "DriveInfo"));
            }
        }
    }
}
