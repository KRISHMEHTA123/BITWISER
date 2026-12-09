using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PCGuardian.Core.Interfaces;
using PCGuardian.Core.Models;

namespace PCGuardian.Infrastructure.Storage;

public sealed class SqliteSnapshotStore : ISnapshotStore
{
    private readonly DbContextOptions<GuardianDbContext> _options;
    private readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.General);

    public SqliteSnapshotStore(DbContextOptions<GuardianDbContext> options)
    {
        _options = options;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var db = new GuardianDbContext(_options);
        await db.Database.EnsureCreatedAsync(cancellationToken);
    }

    public async Task SaveAsync(SystemSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        await using var db = new GuardianDbContext(_options);
        db.SystemSnapshots.Add(new SystemSnapshotEntity
        {
            Timestamp = snapshot.Timestamp,
            OperatingSystem = snapshot.OperatingSystem.Caption,
            HardwareSummary = snapshot.Cpu.Name,
            DriverSummary = string.Join("; ", snapshot.Gpus.Select(gpu => gpu.DriverVersion).Where(version => !string.IsNullOrWhiteSpace(version))),
            SnapshotJson = JsonSerializer.Serialize(snapshot, _jsonOptions)
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<SystemSnapshot>> GetRecentAsync(int count, CancellationToken cancellationToken = default)
    {
        await using var db = new GuardianDbContext(_options);
        var rows = await db.SystemSnapshots
            .AsNoTracking()
            .OrderByDescending(snapshot => snapshot.SnapshotId)
            .Take(Math.Clamp(count, 1, 1000))
            .Select(snapshot => snapshot.SnapshotJson)
            .ToListAsync(cancellationToken);

        return rows
            .Select(json => JsonSerializer.Deserialize<SystemSnapshot>(json, _jsonOptions))
            .Where(snapshot => snapshot is not null)
            .Cast<SystemSnapshot>()
            .ToList();
    }

    public async Task SavePerformanceSampleAsync(PerformanceSample sample, CancellationToken cancellationToken = default)
    {
        await using var db = new GuardianDbContext(_options);
        db.PerformanceSamples.Add(new PerformanceSampleEntity
        {
            Timestamp = sample.Timestamp,
            CpuUsage = sample.CpuUsagePercent,
            RamUsage = sample.MemoryUsagePercent,
            DiskUsage = sample.DiskActivePercent,
            GpuUsage = sample.GpuUsagePercent,
            SensorMeasurementsJson = JsonSerializer.Serialize(new
            {
                sample.AvailableMemoryBytes,
                sample.BatteryPercent,
                sample.Issues
            }, _jsonOptions)
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PerformanceSample>> GetRecentPerformanceSamplesAsync(int count, CancellationToken cancellationToken = default)
    {
        await using var db = new GuardianDbContext(_options);
        var rows = await db.PerformanceSamples
            .AsNoTracking()
            .OrderByDescending(sample => sample.SampleId)
            .Take(Math.Clamp(count, 1, 10_000))
            .ToListAsync(cancellationToken);
        return rows.Select(row =>
        {
            var sensorData = JsonSerializer.Deserialize<SensorData>(row.SensorMeasurementsJson, _jsonOptions) ?? new SensorData();
            return new PerformanceSample(row.Timestamp, row.CpuUsage, row.RamUsage, sensorData.AvailableMemoryBytes, row.DiskUsage, row.GpuUsage, sensorData.BatteryPercent, sensorData.Issues ?? Array.Empty<DataIssue>());
        }).ToList();
    }

    public async Task SaveDiagnosticFindingsAsync(IReadOnlyList<DiagnosticFinding> findings, CancellationToken cancellationToken = default)
    {
        if (findings.Count == 0) return;
        await using var db = new GuardianDbContext(_options);
        db.DiagnosticFindings.AddRange(findings.Select(finding => new DiagnosticFindingEntity
        {
            Category = finding.Category,
            Severity = finding.Severity.ToString(),
            Description = finding.Description,
            Evidence = finding.Evidence,
            Confidence = finding.Confidence.ToString(),
            Timestamp = finding.Timestamp,
            ResolutionStatus = "Open"
        }));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task SaveRepairOperationAsync(RepairExecutionResult result, CancellationToken cancellationToken = default)
    {
        await using var db = new GuardianDbContext(_options);
        db.RepairOperations.Add(new RepairOperationEntity
        {
            OperationType = result.OperationId,
            RiskLevel = "Recorded",
            StartTime = DateTimeOffset.Now,
            EndTime = DateTimeOffset.Now,
            ExecutionStatus = result.Started ? (result.Succeeded ? "Succeeded" : "Failed") : "NotStarted",
            VerificationStatus = result.VerificationPassed ? "Passed" : "NotVerified",
            Result = $"{result.Message}\nExitCode: {result.ExitCode}\nStdOut: {result.StandardOutput}\nStdErr: {result.StandardError}"
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RecordedRepair>> GetRecentRepairsAsync(int count, CancellationToken cancellationToken = default)
    {
        await using var db = new GuardianDbContext(_options);
        return await db.RepairOperations.AsNoTracking()
            .OrderByDescending(item => item.RepairId)
            .Take(count)
            .Select(item => new RecordedRepair(item.OperationType, item.EndTime ?? item.StartTime, item.ExecutionStatus, item.Result))
            .ToListAsync(cancellationToken);
    }

    public async Task SaveActivityAsync(HistoryActivity activity, CancellationToken cancellationToken = default)
    {
        await using var db = new GuardianDbContext(_options);
        db.EventHistory.Add(new EventHistoryEntity
        {
            EventSource = activity.Category,
            EventCode = "PCGuardian.Activity",
            Severity = activity.Status,
            Description = activity.Description,
            Timestamp = activity.Timestamp
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<HistoryActivity>> GetRecentActivityAsync(int count, CancellationToken cancellationToken = default)
    {
        await using var db = new GuardianDbContext(_options);
        return await db.EventHistory.AsNoTracking().Where(item => item.EventCode == "PCGuardian.Activity")
            .OrderByDescending(item => item.EventId).Take(Math.Clamp(count, 1, 1000))
            .Select(item => new HistoryActivity(item.Timestamp, item.EventSource, item.Severity, item.Description))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DiagnosticFinding>> GetRecentDiagnosticFindingsAsync(int count, CancellationToken cancellationToken = default)
    {
        await using var db = new GuardianDbContext(_options);
        var rows = await db.DiagnosticFindings.AsNoTracking()
            .OrderByDescending(item => item.FindingId).Take(Math.Clamp(count, 1, 1000))
            .ToListAsync(cancellationToken);
        return rows.Select(item => new DiagnosticFinding(
            item.Category,
            Enum.TryParse<FindingSeverity>(item.Severity, out var severity) ? severity : FindingSeverity.Informational,
            item.Description, item.Evidence,
            Enum.TryParse<FindingConfidence>(item.Confidence, out var confidence) ? confidence : FindingConfidence.Unconfirmed,
            item.Timestamp)).ToArray();
    }

    private sealed class SensorData
    {
        public double? AvailableMemoryBytes { get; set; }
        public double? BatteryPercent { get; set; }
        public IReadOnlyList<DataIssue>? Issues { get; set; }
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }
}
