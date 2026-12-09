using System.Diagnostics;
using System.Management;
using PCGuardian.Core.Interfaces;
using PCGuardian.Core.Models;

namespace PCGuardian.Windows;

public sealed class WindowsPerformanceCollector : IPerformanceCollector, IDisposable
{
    private readonly PerformanceCounter? _cpuCounter = CreateCounter("Processor", "% Processor Time", "_Total");
    private readonly PerformanceCounter? _diskCounter = CreateCounter("PhysicalDisk", "% Disk Time", "_Total");

    public async Task<PerformanceSample> CollectAsync(CancellationToken cancellationToken = default)
    {
        return await Task.Run(() => CollectCore(cancellationToken), cancellationToken);
    }

    private PerformanceSample CollectCore(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var issues = new List<DataIssue>();
        var cpu = ReadCounter(_cpuCounter, "CPU utilization", issues);
        var disk = ReadCounter(_diskCounter, "Disk activity", issues);
        var (totalMemory, availableMemory) = ReadMemory(issues);
        double? memoryUsage = totalMemory > 0 ? Math.Clamp((1d - (double)availableMemory / totalMemory) * 100d, 0d, 100d) : null;
        var battery = ReadBattery(issues);

        return new PerformanceSample(
            DateTimeOffset.Now,
            NormalizePercent(cpu),
            memoryUsage,
            availableMemory > 0 ? availableMemory : null,
            NormalizePercent(disk),
            null,
            battery,
            issues);
    }

    public void Dispose()
    {
        _cpuCounter?.Dispose();
        _diskCounter?.Dispose();
    }

    private static PerformanceCounter? CreateCounter(string category, string counter, string instance)
    {
        try
        {
            var result = new PerformanceCounter(category, counter, instance, true);
            _ = result.NextValue();
            return result;
        }
        catch
        {
            return null;
        }
    }

    private static double? ReadCounter(PerformanceCounter? counter, string category, List<DataIssue> issues)
    {
        if (counter is null)
        {
            issues.Add(new DataIssue(category, "This Windows performance counter is unavailable."));
            return null;
        }

        try { return counter.NextValue(); }
        catch (Exception ex)
        {
            issues.Add(new DataIssue(category, "The performance counter could not be read.", ex.Message));
            return null;
        }
    }

    private static (ulong Total, ulong Available) ReadMemory(List<DataIssue> issues)
    {
        try
        {
            using var computer = new ManagementObjectSearcher("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem").Get();
            using var operatingSystem = new ManagementObjectSearcher("SELECT FreePhysicalMemory FROM Win32_OperatingSystem").Get();
            var total = Convert.ToUInt64(computer.Cast<ManagementObject>().FirstOrDefault()?["TotalPhysicalMemory"] ?? 0UL);
            var freeKilobytes = Convert.ToUInt64(operatingSystem.Cast<ManagementObject>().FirstOrDefault()?["FreePhysicalMemory"] ?? 0UL);
            return (total, freeKilobytes * 1024UL);
        }
        catch (Exception ex)
        {
            issues.Add(new DataIssue("Memory utilization", "Available memory could not be read.", ex.Message));
            return (0, 0);
        }
    }

    private static double? ReadBattery(List<DataIssue> issues)
    {
        try
        {
            using var results = new ManagementObjectSearcher("SELECT EstimatedChargeRemaining FROM Win32_Battery").Get();
            var value = results.Cast<ManagementObject>().FirstOrDefault()?["EstimatedChargeRemaining"];
            return value is null ? null : Math.Clamp(Convert.ToDouble(value), 0d, 100d);
        }
        catch (Exception ex)
        {
            issues.Add(new DataIssue("Battery", "Battery telemetry is unavailable on this system.", ex.Message));
            return null;
        }
    }

    private static double? NormalizePercent(double? value) => value is null ? null : Math.Clamp(value.Value, 0d, 100d);
}
