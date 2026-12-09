using System.Windows;
using System.Windows.Controls;

namespace PCGuardian.App.Views;

public partial class DriversView : UserControl
{
    public DriversView() => InitializeComponent();

    private void OpenWindowsUpdate_Click(object sender, RoutedEventArgs e) => WindowsSettingsLinks.OpenWindowsUpdate(Window.GetWindow(this));
    private void OpenDeviceManager_Click(object sender, RoutedEventArgs e) => WindowsSettingsLinks.OpenDeviceManager(Window.GetWindow(this));
}
