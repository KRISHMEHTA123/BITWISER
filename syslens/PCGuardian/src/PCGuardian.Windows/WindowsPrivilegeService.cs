using System.Security.Principal;
using PCGuardian.Core.Interfaces;

namespace PCGuardian.Windows;

public sealed class WindowsPrivilegeService : IPrivilegeService
{
    public bool IsAdministrator
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }
}
