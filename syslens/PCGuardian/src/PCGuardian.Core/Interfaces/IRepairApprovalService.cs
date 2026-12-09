using PCGuardian.Core.Models;

namespace PCGuardian.Core.Interfaces;

public interface IRepairApprovalService
{
    Task<bool> ConfirmAsync(RepairOperationDefinition operation);
}
