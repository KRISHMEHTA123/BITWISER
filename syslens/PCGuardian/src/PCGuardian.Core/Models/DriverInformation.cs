namespace PCGuardian.Core.Models;

public sealed record DriverInformation(
    string DeviceName,
    string Manufacturer,
    string Version,
    DateTimeOffset? DriverDate,
    string? InfName,
    string? DeviceId,
    bool HasProblem);
