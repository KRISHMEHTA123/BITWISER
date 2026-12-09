using System.Windows;
using System.IO;
using PCGuardian.App.ViewModels;
using PCGuardian.Infrastructure;
using PCGuardian.Infrastructure.Logging;
using PCGuardian.Windows;

namespace PCGuardian.App;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var dataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PCGuardian");
        Directory.CreateDirectory(dataDirectory);
        var logger = GuardianLogging.Configure(Path.Combine(dataDirectory, "logs"));
        var store = InfrastructureFactory.CreateSnapshotStore(Path.Combine(dataDirectory, "pcguardian.db"));
        var window = new MainWindow
        {
        };
        var viewModel = new MainViewModel(new WindowsSystemInformationCollector(), store, new WindowsPerformanceCollector(),
            new WindowsDiagnosticScanner(), new WindowsDriverInventoryCollector(), new WindowsDriverUpdateScanner(),
            new PCGuardian.RepairEngine.PredefinedRepairEngine(new WindowsPrivilegeService()), new WpfRepairApprovalService(window), logger);
        window.DataContext = viewModel;
        MainWindow = window;
        await viewModel.LoadPreferencesAsync();
        window.Show();
        await viewModel.RefreshAsync();
        await viewModel.RefreshDriversAsync();
        _ = viewModel.StartMonitoringAsync();
        window.Closed += async (_, _) => await viewModel.DisposeAsync();
        if (viewModel.RunQuickScanAtLaunch)
            await viewModel.ScanDiagnosticsAsync(quick: true);
    }
}
