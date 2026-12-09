using PCGuardian.Core.Models;
using PCGuardian.Infrastructure;
using PCGuardian.Windows;

namespace PCGuardian.Tests;

public sealed class SystemFoundationTests
{
    [Fact]
    public async Task WindowsCollector_returns_real_system_identity()
    {
        var snapshot = await new WindowsSystemInformationCollector().CollectAsync();

        Assert.NotNull(snapshot);
        Assert.NotEqual("Unavailable", snapshot.OperatingSystem.Caption);
        Assert.NotEqual("Unavailable", snapshot.Cpu.Name);
        Assert.True(snapshot.Cpu.LogicalProcessors > 0);
        Assert.True(snapshot.Memory.TotalBytes > 0);
        Assert.NotEmpty(snapshot.Storage);
    }

    [Fact]
    public async Task SqliteStore_persists_and_reads_a_snapshot()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"pcguardian-test-{Guid.NewGuid():N}.db");
        try
        {
            await using var store = InfrastructureFactory.CreateSnapshotStore(databasePath);
            await store.InitializeAsync();
            var snapshot = new SystemSnapshot(
                DateTimeOffset.UtcNow,
                new OsInformation("Windows", "11", "test", "x64"),
                new CpuInformation("Test CPU", 4, 8, 3200),
                new MemoryInformation(16_000, 8_000),
                Array.Empty<GpuInformation>(),
                Array.Empty<StorageInformation>(),
                Array.Empty<DataIssue>());

            await store.SaveAsync(snapshot);
            var recent = await store.GetRecentAsync(1);

            var saved = Assert.Single(recent);
            Assert.Equal("Test CPU", saved.Cpu.Name);
            Assert.Equal(snapshot.Timestamp, saved.Timestamp);
        }
        finally
        {
            if (File.Exists(databasePath)) File.Delete(databasePath);
            if (File.Exists(databasePath + "-shm")) File.Delete(databasePath + "-shm");
            if (File.Exists(databasePath + "-wal")) File.Delete(databasePath + "-wal");
        }
    }

    [Fact]
    public async Task WindowsPerformanceCollector_returns_live_memory_and_cpu_data()
    {
        using var collector = new WindowsPerformanceCollector();
        var sample = await collector.CollectAsync();

        Assert.NotNull(sample);
        Assert.NotNull(sample.MemoryUsagePercent);
        Assert.InRange(sample.MemoryUsagePercent!.Value, 0, 100);
        Assert.True(sample.AvailableMemoryBytes > 0);
    }

    [Fact]
    public async Task WindowsDriverInventoryCollector_returns_real_driver_records()
    {
        var drivers = await new WindowsDriverInventoryCollector().CollectAsync();

        Assert.NotNull(drivers);
        Assert.NotEmpty(drivers);
        Assert.Contains(drivers, driver => !string.IsNullOrWhiteSpace(driver.DeviceName));
    }

    [Fact]
    public async Task WindowsDiagnosticScanner_returns_evidence_backed_findings_without_repairs()
    {
        var findings = await new WindowsDiagnosticScanner().ScanAsync();

        Assert.NotNull(findings);
        Assert.All(findings, finding =>
        {
            Assert.False(string.IsNullOrWhiteSpace(finding.Description));
            Assert.False(string.IsNullOrWhiteSpace(finding.Evidence));
            Assert.NotEqual(FindingConfidence.Unconfirmed, finding.Confidence);
        });
    }
}
