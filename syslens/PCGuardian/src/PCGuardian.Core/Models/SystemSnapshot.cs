namespace PCGuardian.Core.Models;

public enum DataStatus
{
    Available,
    Unavailable,
    Failed
}

public sealed record DataIssue(string Category, string Message, string? Detail = null);

public sealed record OsInformation(
    string Caption,
    string Version,
    string Build,
    string Architecture,
    DataStatus Status = DataStatus.Available);

public sealed record CpuInformation(
    string Name,
    int PhysicalCores,
    int LogicalProcessors,
    double? MaxFrequencyMhz,
    DataStatus Status = DataStatus.Available);

public sealed record MemoryInformation(
    ulong TotalBytes,
    ulong AvailableBytes,
    DataStatus Status = DataStatus.Available);

public sealed record GpuInformation(
    string Name,
    ulong? AdapterMemoryBytes,
    string? DriverVersion,
    DataStatus Status = DataStatus.Available);

public sealed record StorageInformation(
    string Drive,
    string? VolumeLabel,
    string? FileSystem,
    long TotalBytes,
    long AvailableBytes,
    DataStatus Status = DataStatus.Available);

public sealed record SystemConfiguration(
    DateTimeOffset? InstalledAt,
    DateTimeOffset? LastBoot,
    string? Bios,
    bool? SecureBootEnabled,
    string? TpmSpecification,
    string? Displays,
    string? AudioDevices,
    string? ConnectedAdapters);

public sealed record SystemSnapshot(
    DateTimeOffset Timestamp,
    OsInformation OperatingSystem,
    CpuInformation Cpu,
    MemoryInformation Memory,
    IReadOnlyList<GpuInformation> Gpus,
    IReadOnlyList<StorageInformation> Storage,
    IReadOnlyList<DataIssue> Issues)
{
    public SystemConfiguration? Configuration { get; init; }
}
