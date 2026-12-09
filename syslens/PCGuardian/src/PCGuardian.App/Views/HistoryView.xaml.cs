using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using PCGuardian.App.ViewModels;

namespace PCGuardian.App.Views;

public partial class HistoryView : UserControl
{
    public HistoryView() => InitializeComponent();

    private void ChooseReport_Click(object sender, RoutedEventArgs e)
    {
        ReportCenter.BringIntoView();
        ReportCenter.Focus();
    }

    private void ViewAll_Click(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        var showAll = Equals(button.Content, "View All");
        ActivityItems.SetBinding(ItemsControl.ItemsSourceProperty, new Binding(
            showAll ? nameof(MainViewModel.ActivityTimeline) : nameof(MainViewModel.RecentActivity)));
        button.Content = showAll ? "Show Recent" : "View All";
    }

    private void OpenReport_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { CommandParameter: string path } || DataContext is not MainViewModel viewModel ||
            !viewModel.GeneratedReports.Any(report => report.Path == path))
            return;
        OpenStatus.Text = string.Empty;
        if (!File.Exists(path))
        {
            OpenStatus.Text = "This report has been moved or removed.";
            return;
        }
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Win32Exception ex) { OpenStatus.Text = $"The report could not be opened. {ex.Message}"; }
    }
}
