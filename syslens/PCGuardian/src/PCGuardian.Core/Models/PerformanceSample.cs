namespace PCGuardian.Core.Models;

public sealed record PerformanceSample(
    DateTimeOffset Timestamp,
    double? CpuUsagePercent,
    double? MemoryUsagePercent,
    double? AvailableMemoryBytes,
    double? DiskActivePercent,
    double? GpuUsagePercent,
    double? BatteryPercent,
    IReadOnlyList<DataIssue> Issues);
