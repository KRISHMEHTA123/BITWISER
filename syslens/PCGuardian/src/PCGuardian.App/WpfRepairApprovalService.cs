using System.Windows;
using PCGuardian.Core.Interfaces;
using PCGuardian.Core.Models;

namespace PCGuardian.App;

public sealed class WpfRepairApprovalService(Window owner) : IRepairApprovalService
{
    public Task<bool> ConfirmAsync(RepairOperationDefinition operation)
    {
        var permission = operation.Permission == PermissionRequirement.Administrator
            ? "This operation requires administrator permission."
            : "This operation runs with the current user permission.";
        var message = $"{operation.Purpose}\n\nRisk: {operation.Risk}\n{permission}\n\nExpected result: {operation.ExpectedResult}\n\nRun this approved operation now?";
        var result = MessageBox.Show(owner, message, operation.Name, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        return Task.FromResult(result == MessageBoxResult.Yes);
    }
}
