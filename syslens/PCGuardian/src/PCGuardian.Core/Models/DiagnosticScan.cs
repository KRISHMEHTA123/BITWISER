namespace PCGuardian.Core.Models;

public enum DiagnosticCheck
{
    SystemEvents,
    ApplicationEvents,
    Devices,
    Storage
}

public static class DiagnosticScan
{
    public static IReadOnlyList<DiagnosticCheck> FullChecks { get; } =
        Array.AsReadOnly(new[] { DiagnosticCheck.SystemEvents, DiagnosticCheck.ApplicationEvents, DiagnosticCheck.Devices, DiagnosticCheck.Storage });

    public static IReadOnlyList<DiagnosticCheck> QuickChecks { get; } =
        Array.AsReadOnly(new[] { DiagnosticCheck.Devices, DiagnosticCheck.Storage });
}
