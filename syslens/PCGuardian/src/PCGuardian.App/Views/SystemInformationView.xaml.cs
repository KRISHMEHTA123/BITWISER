using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using PCGuardian.App.ViewModels;

namespace PCGuardian.App.Views;

public partial class SystemInformationView : UserControl
{
    public SystemInformationView() => InitializeComponent();

    private void CopySummary_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel { HasSystemSnapshot: true } viewModel) return;
        try
        {
            Clipboard.SetText(viewModel.CreateSystemInfoSummary());
            ActionStatus.Text = "System summary copied.";
        }
        catch (ExternalException)
        {
            ActionStatus.Text = "The clipboard is busy. Try copying again.";
        }
    }

    private async void ExportSystemInfo_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel { HasSystemSnapshot: true } viewModel) return;
        var dialog = new SaveFileDialog
        {
            FileName = "PC Guardian System Information",
            DefaultExt = ".txt",
            Filter = "Text files (*.txt)|*.txt"
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
        try
        {
            await File.WriteAllTextAsync(dialog.FileName, viewModel.CreateSystemInfoSummary());
            ActionStatus.Text = $"System information exported to {dialog.FileName}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            ActionStatus.Text = $"System information could not be saved. {ex.Message}";
        }
    }

    private void OpenDeviceManager_Click(object sender, RoutedEventArgs e) => WindowsSettingsLinks.OpenDeviceManager(Window.GetWindow(this));
    private void OpenSystemSettings_Click(object sender, RoutedEventArgs e) => WindowsSettingsLinks.OpenSystemSettings(Window.GetWindow(this));
    private void OpenWindowsUpdate_Click(object sender, RoutedEventArgs e) => WindowsSettingsLinks.OpenWindowsUpdate(Window.GetWindow(this));
}
