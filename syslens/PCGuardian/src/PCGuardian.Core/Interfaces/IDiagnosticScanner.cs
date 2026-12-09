using PCGuardian.Core.Models;

namespace PCGuardian.Core.Interfaces;

public interface IDiagnosticScanner
{
    Task<IReadOnlyList<DiagnosticFinding>> ScanAsync(CancellationToken cancellationToken = default,
        bool quick = false, IProgress<int>? completedChecks = null);
}
