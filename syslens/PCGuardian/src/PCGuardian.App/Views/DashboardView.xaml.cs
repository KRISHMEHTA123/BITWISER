using System.Windows;
using System.Windows.Controls;

namespace PCGuardian.App.Views;

public partial class DashboardView : UserControl
{
    public DashboardView() => InitializeComponent();

    private void MetricCards_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        MetricCards.Columns = e.NewSize.Width >= 940 ? 5 : e.NewSize.Width >= 570 ? 3 : 2;
    }
}
