using System.Management;
using PCGuardian.Core.Interfaces;
using PCGuardian.Core.Models;

namespace PCGuardian.Windows;

public sealed class WindowsDriverInventoryCollector : IDriverInventoryCollector
{
    public Task<IReadOnlyList<DriverInformation>> CollectAsync(CancellationToken cancellationToken = default) => Task.Run<IReadOnlyList<DriverInformation>>(() =>
    {
        var drivers = new List<DriverInformation>();
        using var searcher = new ManagementObjectSearcher("SELECT DeviceName, Manufacturer, DriverVersion, DriverDate, InfName, DeviceID FROM Win32_PnPSignedDriver WHERE DeviceName IS NOT NULL");
        using var results = searcher.Get();
        foreach (ManagementObject item in results)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DateTimeOffset? driverDate = DateTimeOffset.TryParse(item["DriverDate"]?.ToString(), out var parsed) ? parsed : null;
            var version = item["DriverVersion"]?.ToString();
            drivers.Add(new DriverInformation(
                item["DeviceName"]?.ToString() ?? "Unknown device",
                item["Manufacturer"]?.ToString() ?? "Unknown manufacturer",
                string.IsNullOrWhiteSpace(version) ? "Unavailable" : version,
                driverDate,
                item["InfName"]?.ToString(),
                item["DeviceID"]?.ToString(),
                false));
        }
        return (IReadOnlyList<DriverInformation>)drivers.OrderByDescending(item => item.HasProblem).ThenBy(item => item.DeviceName).ToList();
    }, cancellationToken);
}
