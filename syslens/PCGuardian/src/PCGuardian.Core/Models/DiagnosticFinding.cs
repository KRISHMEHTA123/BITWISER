namespace PCGuardian.Core.Models;

public enum FindingSeverity
{
    Informational,
    Low,
    Medium,
    High,
    Critical
}

public enum FindingConfidence
{
    Confirmed,
    Probable,
    Possible,
    Unconfirmed
}

public sealed record DiagnosticFinding(
    string Category,
    FindingSeverity Severity,
    string Description,
    string Evidence,
    FindingConfidence Confidence,
    DateTimeOffset Timestamp,
    string? Source = null,
    string? EventCode = null);
