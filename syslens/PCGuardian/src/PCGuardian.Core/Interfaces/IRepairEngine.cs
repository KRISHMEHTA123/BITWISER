using PCGuardian.Core.Models;

namespace PCGuardian.Core.Interfaces;

public interface IRepairEngine
{
    IReadOnlyList<RepairOperationDefinition> GetAvailableOperations();
    Task<RepairExecutionResult> ExecuteAsync(RepairExecutionRequest request, CancellationToken cancellationToken = default);
}
