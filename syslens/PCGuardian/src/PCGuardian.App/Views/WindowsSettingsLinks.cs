using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace PCGuardian.App.Views;

internal static class WindowsSettingsLinks
{
    public static void OpenWindowsUpdate(Window owner) => Open(owner, "Windows Update", "ms-settings:windowsupdate");
    public static void OpenSystemSettings(Window owner) => Open(owner, "System Settings", "ms-settings:about");
    public static void OpenDeviceManager(Window owner) =>
        Open(owner, "Device Manager", Path.Combine(Environment.SystemDirectory, "mmc.exe"), "devmgmt.msc");

    private static void Open(Window owner, string title, string file, string arguments = "")
    {
        try
        {
            Process.Start(new ProcessStartInfo(file) { Arguments = arguments, UseShellExecute = true });
        }
        catch (Win32Exception ex)
        {
            MessageBox.Show(owner, ex.Message, $"Could not open {title}", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
