using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using PCGuardian.App.ViewModels;

namespace PCGuardian.App.Views;

public partial class SettingsView : UserControl
{
    public SettingsView() => InitializeComponent();

    private void BrowseReportFolder_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel viewModel) return;
        var dialog = new OpenFolderDialog { Title = "Choose a report folder" };
        if (Directory.Exists(viewModel.PreferredReportFolder))
            dialog.InitialDirectory = viewModel.PreferredReportFolder;
        if (dialog.ShowDialog(Window.GetWindow(this)) == true)
            viewModel.PreferredReportFolder = dialog.FolderName;
    }

    private void OpenDataFolder_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel viewModel) return;
        try
        {
            Process.Start(new ProcessStartInfo(viewModel.DataDirectory) { UseShellExecute = true });
            FolderStatus.Text = string.Empty;
        }
        catch (Win32Exception ex)
        {
            FolderStatus.Text = $"The data folder could not be opened. {ex.Message}";
        }
    }
}
