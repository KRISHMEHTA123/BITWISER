using System.Management;
using System.Net.NetworkInformation;
using System.Security;
using Microsoft.Win32;
using PCGuardian.Core.Interfaces;
using PCGuardian.Core.Models;

namespace PCGuardian.Windows;

public sealed class WindowsSystemInformationCollector : ISystemInformationCollector
{
    public Task<SystemSnapshot> CollectAsync(CancellationToken cancellationToken = default) =>
        Task.Run(() => Collect(cancellationToken), cancellationToken);

    private static SystemSnapshot Collect(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var issues = new List<DataIssue>();
        var os = ReadOperatingSystem(issues);
        var cpu = ReadCpu(issues);
        var memory = ReadMemory(issues);
        var gpus = ReadGpus(issues);
        var storage = ReadStorage(issues);

        var windows = ReadOptional(issues, "Windows details", () => ReadWmi(
            @"root\cimv2", "SELECT Caption, InstallDate, LastBootUpTime FROM Win32_OperatingSystem",
            item => (Caption: item["Caption"]?.ToString()?.Trim(), Install: ParseWmiDate(item["InstallDate"]), Boot: ParseWmiDate(item["LastBootUpTime"])))
            .FirstOrDefault());
        if (!string.IsNullOrWhiteSpace(windows.Caption))
            os = os with { Caption = windows.Caption };
        cancellationToken.ThrowIfCancellationRequested();

        var configuration = new SystemConfiguration(
            windows.Install,
            windows.Boot,
            ReadOptional(issues, "BIOS", () => JoinValues(ReadWmi(@"root\cimv2",
                "SELECT Manufacturer, SMBIOSBIOSVersion FROM Win32_BIOS",
                item => JoinValues([item["Manufacturer"]?.ToString(), item["SMBIOSBIOSVersion"]?.ToString()], " ")))),
            ReadOptional<bool?>(issues, "Secure Boot", ReadSecureBoot),
            ReadOptional(issues, "TPM", () => JoinValues(ReadWmi(@"root\cimv2\Security\MicrosoftTpm",
                "SELECT SpecVersion FROM Win32_Tpm", item => item["SpecVersion"]?.ToString()))),
            ReadOptional(issues, "Display", () => JoinValues(ReadWmi(@"root\cimv2",
                "SELECT CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate FROM Win32_VideoController",
                FormatDisplay))),
            ReadOptional(issues, "Audio", () => JoinValues(ReadWmi(@"root\cimv2",
                "SELECT Name FROM Win32_SoundDevice", item => item["Name"]?.ToString()))),
            ReadOptional(issues, "Network", () => JoinValues(NetworkInterface.GetAllNetworkInterfaces()
                .Where(adapter => adapter.OperationalStatus == OperationalStatus.Up &&
                    adapter.NetworkInterfaceType is not NetworkInterfaceType.Loopback and not NetworkInterfaceType.Tunnel)
                .Select(adapter => adapter.Description))));

        return new SystemSnapshot(
            DateTimeOffset.Now,
            os,
            cpu,
            memory,
            gpus,
            storage,
            issues)
        {
            Configuration = configuration
        };
    }

    private static T ReadOptional<T>(List<DataIssue> issues, string category, Func<T> read)
    {
        try { return read(); }
        catch (Exception ex) when (ex is ManagementException or UnauthorizedAccessException or SecurityException or
            System.Runtime.InteropServices.COMException or NetworkInformationException or ArgumentException or System.IO.IOException)
        {
            issues.Add(new DataIssue(category, $"{category} information could not be read.", ex.Message));
            return default!;
        }
    }

    private static IReadOnlyList<T> ReadWmi<T>(string scope, string query, Func<ManagementObject, T> select)
    {
        using var searcher = new ManagementObjectSearcher(scope, query);
        using var items = searcher.Get();
        var values = new List<T>();
        foreach (ManagementObject item in items)
        {
            using (item) values.Add(select(item));
        }
        return values;
    }

    private static DateTimeOffset? ParseWmiDate(object? value) =>
        value is string text && !string.IsNullOrWhiteSpace(text)
            ? new DateTimeOffset(ManagementDateTimeConverter.ToDateTime(text))
            : null;

    private static string? JoinValues(IEnumerable<string?> values, string separator = " · ")
    {
        var joined = string.Join(separator, values.Where(value => !string.IsNullOrWhiteSpace(value)).Distinct());
        return joined.Length == 0 ? null : joined;
    }

    private static bool? ReadSecureBoot()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State");
        return key?.GetValue("UEFISecureBootEnabled") switch { 1 => true, 0 => false, _ => null };
    }

    private static string? FormatDisplay(ManagementObject item)
    {
        if (item["CurrentHorizontalResolution"] is not uint width || width == 0 ||
            item["CurrentVerticalResolution"] is not uint height || height == 0)
            return null;
        return item["CurrentRefreshRate"] is uint refresh && refresh > 1
            ? $"{width} × {height} at {refresh} Hz"
            : $"{width} × {height}";
    }

    private static OsInformation ReadOperatingSystem(List<DataIssue> issues)
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            var caption = key?.GetValue("ProductName")?.ToString() ?? "Windows";
            var version = key?.GetValue("DisplayVersion")?.ToString() ?? Environment.OSVersion.Version.ToString();
            var build = key?.GetValue("CurrentBuild")?.ToString() ?? Environment.OSVersion.Version.Build.ToString();
            return new OsInformation(caption, version, build, Environment.Is64BitOperatingSystem ? "x64" : "x86");
        }
        catch (Exception ex)
        {
            issues.Add(new DataIssue("Operating system", "Windows version information is unavailable.", ex.Message));
            return new OsInformation("Unavailable", "Unavailable", "Unavailable", Environment.Is64BitOperatingSystem ? "x64" : "x86", DataStatus.Failed);
        }
    }

    private static CpuInformation ReadCpu(List<DataIssue> issues)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed FROM Win32_Processor");
            using var results = searcher.Get();
            var item = results.Cast<ManagementObject>().FirstOrDefault();
            if (item is null)
            {
                throw new InvalidOperationException("Win32_Processor returned no records.");
            }

            return new CpuInformation(
                item["Name"]?.ToString()?.Trim() ?? "Unknown processor",
                Convert.ToInt32(item["NumberOfCores"] ?? 0),
                Convert.ToInt32(item["NumberOfLogicalProcessors"] ?? 0),
                Convert.ToDouble(item["MaxClockSpeed"] ?? 0));
        }
        catch (Exception ex)
        {
            issues.Add(new DataIssue("CPU", "Processor information is unavailable.", ex.Message));
            return new CpuInformation("Unavailable", 0, 0, null, DataStatus.Failed);
        }
    }

    private static MemoryInformation ReadMemory(List<DataIssue> issues)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem");
            using var results = searcher.Get();
            var item = results.Cast<ManagementObject>().FirstOrDefault();
            var total = Convert.ToUInt64(item?["TotalPhysicalMemory"] ?? 0UL);
            using var osSearcher = new ManagementObjectSearcher("SELECT FreePhysicalMemory FROM Win32_OperatingSystem");
            using var osResults = osSearcher.Get();
            var freeKilobytes = Convert.ToUInt64(osResults.Cast<ManagementObject>().FirstOrDefault()?["FreePhysicalMemory"] ?? 0UL);
            var available = freeKilobytes * 1024UL;
            return new MemoryInformation(total, available);
        }
        catch (Exception ex)
        {
            issues.Add(new DataIssue("Memory", "Physical memory information is unavailable.", ex.Message));
            return new MemoryInformation(0, 0, DataStatus.Failed);
        }
    }

    private static IReadOnlyList<GpuInformation> ReadGpus(List<DataIssue> issues)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name, AdapterRAM, DriverVersion FROM Win32_VideoController");
            using var results = searcher.Get();
            var gpus = results.Cast<ManagementObject>().Select(item => new GpuInformation(
                item["Name"]?.ToString()?.Trim() ?? "Unknown GPU",
                item["AdapterRAM"] is null ? null : Convert.ToUInt64(item["AdapterRAM"]),
                item["DriverVersion"]?.ToString())).ToList();
            return gpus;
        }
        catch (Exception ex)
        {
            issues.Add(new DataIssue("GPU", "Graphics adapter information is unavailable.", ex.Message));
            return Array.Empty<GpuInformation>();
        }
    }

    private static IReadOnlyList<StorageInformation> ReadStorage(List<DataIssue> issues)
    {
        try
        {
            return DriveInfo.GetDrives()
                .Where(drive => drive.IsReady)
                .Select(drive => new StorageInformation(
                    drive.Name,
                    drive.VolumeLabel,
                    drive.DriveFormat,
                    drive.TotalSize,
                    drive.AvailableFreeSpace))
                .ToList();
        }
        catch (Exception ex)
        {
            issues.Add(new DataIssue("Storage", "One or more storage volumes could not be read.", ex.Message));
            return Array.Empty<StorageInformation>();
        }
    }
}
