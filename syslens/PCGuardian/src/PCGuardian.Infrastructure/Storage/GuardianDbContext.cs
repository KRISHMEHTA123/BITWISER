using Microsoft.EntityFrameworkCore;

namespace PCGuardian.Infrastructure.Storage;

public sealed class SystemSnapshotEntity
{
    public long SnapshotId { get; set; }
    public DateTimeOffset Timestamp { get; set; }
    public string OperatingSystem { get; set; } = string.Empty;
    public string HardwareSummary { get; set; } = string.Empty;
    public string DriverSummary { get; set; } = string.Empty;
    public string SnapshotJson { get; set; } = string.Empty;
}

public sealed class PerformanceSampleEntity
{
    public long SampleId { get; set; }
    public DateTimeOffset Timestamp { get; set; }
    public double? CpuUsage { get; set; }
    public double? GpuUsage { get; set; }
    public double? RamUsage { get; set; }
    public double? DiskUsage { get; set; }
    public string SensorMeasurementsJson { get; set; } = "{}";
}

public sealed class DriverInventoryEntity
{
    public long DriverId { get; set; }
    public string DeviceName { get; set; } = string.Empty;
    public string Manufacturer { get; set; } = string.Empty;
    public string HardwareId { get; set; } = string.Empty;
    public string DriverVersion { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string InfName { get; set; } = string.Empty;
    public string DeviceStatus { get; set; } = string.Empty;
    public DateTimeOffset LastScanned { get; set; }
}

public sealed class DiagnosticFindingEntity
{
    public long FindingId { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Severity { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Evidence { get; set; } = string.Empty;
    public string Confidence { get; set; } = string.Empty;
    public DateTimeOffset Timestamp { get; set; }
    public string ResolutionStatus { get; set; } = string.Empty;
}

public sealed class RepairOperationEntity
{
    public long RepairId { get; set; }
    public long? FindingId { get; set; }
    public string OperationType { get; set; } = string.Empty;
    public string RiskLevel { get; set; } = string.Empty;
    public DateTimeOffset StartTime { get; set; }
    public DateTimeOffset? EndTime { get; set; }
    public string ExecutionStatus { get; set; } = string.Empty;
    public string VerificationStatus { get; set; } = string.Empty;
    public string Result { get; set; } = string.Empty;
}

public sealed class ApplicationSettingEntity
{
    public string SettingKey { get; set; } = string.Empty;
    public string SettingValue { get; set; } = string.Empty;
}

public sealed class EventHistoryEntity
{
    public long EventId { get; set; }
    public string EventSource { get; set; } = string.Empty;
    public string EventCode { get; set; } = string.Empty;
    public string Severity { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTimeOffset Timestamp { get; set; }
}

public sealed class GuardianDbContext(DbContextOptions<GuardianDbContext> options) : DbContext(options)
{
    public DbSet<SystemSnapshotEntity> SystemSnapshots => Set<SystemSnapshotEntity>();
    public DbSet<PerformanceSampleEntity> PerformanceSamples => Set<PerformanceSampleEntity>();
    public DbSet<DriverInventoryEntity> DriverInventory => Set<DriverInventoryEntity>();
    public DbSet<DiagnosticFindingEntity> DiagnosticFindings => Set<DiagnosticFindingEntity>();
    public DbSet<RepairOperationEntity> RepairOperations => Set<RepairOperationEntity>();
    public DbSet<ApplicationSettingEntity> ApplicationSettings => Set<ApplicationSettingEntity>();
    public DbSet<EventHistoryEntity> EventHistory => Set<EventHistoryEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SystemSnapshotEntity>().HasKey(item => item.SnapshotId);
        modelBuilder.Entity<PerformanceSampleEntity>().HasKey(item => item.SampleId);
        modelBuilder.Entity<DriverInventoryEntity>().HasKey(item => item.DriverId);
        modelBuilder.Entity<DiagnosticFindingEntity>().HasKey(item => item.FindingId);
        modelBuilder.Entity<RepairOperationEntity>().HasKey(item => item.RepairId);
        modelBuilder.Entity<EventHistoryEntity>().HasKey(item => item.EventId);
        modelBuilder.Entity<ApplicationSettingEntity>().HasKey(setting => setting.SettingKey);
        modelBuilder.Entity<SystemSnapshotEntity>().HasIndex(snapshot => snapshot.Timestamp);
        modelBuilder.Entity<PerformanceSampleEntity>().HasIndex(sample => sample.Timestamp);
        modelBuilder.Entity<EventHistoryEntity>().HasIndex(item => item.Timestamp);
    }
}
