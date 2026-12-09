namespace PCGuardian.Core.Models;

public enum RepairRisk
{
    Low,
    Moderate,
    High
}

public enum PermissionRequirement
{
    StandardUser,
    Administrator
}

public sealed record RepairOperationDefinition(
    string Id,
    string Name,
    string Purpose,
    RepairRisk Risk,
    PermissionRequirement Permission,
    string Executable,
    IReadOnlyList<string> Arguments,
    string ExpectedResult,
    bool RequiresExplicitConfirmation,
    bool IsDiagnosticOnly = false);

public sealed record RepairExecutionRequest(string OperationId, bool Confirmed);

public sealed record RecordedRepair(string OperationId, DateTimeOffset Timestamp, string Status, string Details);

public sealed record RepairExecutionResult(
    string OperationId,
    bool Started,
    bool Succeeded,
    int? ExitCode,
    string StandardOutput,
    string StandardError,
    string Message,
    bool WasCancelled,
    bool VerificationPassed);
