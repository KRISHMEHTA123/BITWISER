using PCGuardian.Core.Models;

namespace PCGuardian.Core.Interfaces;

public interface ISnapshotStore : IAsyncDisposable
{
    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(SystemSnapshot snapshot, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SystemSnapshot>> GetRecentAsync(int count, CancellationToken cancellationToken = default);
    Task SavePerformanceSampleAsync(PerformanceSample sample, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PerformanceSample>> GetRecentPerformanceSamplesAsync(int count, CancellationToken cancellationToken = default);
    Task SaveDiagnosticFindingsAsync(IReadOnlyList<DiagnosticFinding> findings, CancellationToken cancellationToken = default);
    Task SaveRepairOperationAsync(RepairExecutionResult result, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RecordedRepair>> GetRecentRepairsAsync(int count, CancellationToken cancellationToken = default);
    Task SaveActivityAsync(HistoryActivity activity, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<HistoryActivity>> GetRecentActivityAsync(int count, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DiagnosticFinding>> GetRecentDiagnosticFindingsAsync(int count, CancellationToken cancellationToken = default);
}
