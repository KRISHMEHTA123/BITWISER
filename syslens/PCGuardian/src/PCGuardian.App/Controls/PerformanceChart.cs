using System.Collections;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Media;
using PCGuardian.Core.Models;

namespace PCGuardian.App.Controls;

public sealed class PerformanceChart : FrameworkElement
{
    public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(nameof(ItemsSource), typeof(IEnumerable), typeof(PerformanceChart), new FrameworkPropertyMetadata(null, OnItemsSourceChanged));
    public static readonly DependencyProperty MetricProperty = DependencyProperty.Register(nameof(Metric), typeof(string), typeof(PerformanceChart), new FrameworkPropertyMetadata("CPU", FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty LineBrushProperty = DependencyProperty.Register(nameof(LineBrush), typeof(Brush), typeof(PerformanceChart), new FrameworkPropertyMetadata(Brushes.DodgerBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    private INotifyCollectionChanged? _collection;
    public IEnumerable? ItemsSource { get => (IEnumerable?)GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }
    public string Metric { get => (string)GetValue(MetricProperty); set => SetValue(MetricProperty, value); }
    public Brush LineBrush { get => (Brush)GetValue(LineBrushProperty); set => SetValue(LineBrushProperty, value); }

    private static void OnItemsSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var chart = (PerformanceChart)d;
        if (chart._collection is not null) chart._collection.CollectionChanged -= chart.CollectionChanged;
        chart._collection = e.NewValue as INotifyCollectionChanged;
        if (chart._collection is not null) chart._collection.CollectionChanged += chart.CollectionChanged;
        chart.InvalidateVisual();
    }

    private void CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => Dispatcher.BeginInvoke(InvalidateVisual);

    protected override Size MeasureOverride(Size availableSize) => new(availableSize.Width, Math.Min(availableSize.Height, 220));

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var width = ActualWidth;
        var height = ActualHeight;
        if (width < 20 || height < 20) return;
        var compact = height < 70;
        var plot = compact
            ? new Rect(2, 4, width - 4, height - 8)
            : new Rect(34, 14, Math.Max(1, width - 48), Math.Max(1, height - 34));
        var gridPen = new Pen(new SolidColorBrush(Color.FromRgb(220, 229, 240)), 1);
        for (var row = 0; !compact && row <= 4; row++)
        {
            var y = plot.Top + plot.Height * row / 4;
            dc.DrawLine(gridPen, new Point(plot.Left, y), new Point(plot.Right, y));
        }
        var values = ItemsSource?.Cast<PerformanceSample>().Take(120).Reverse().ToList() ?? new List<PerformanceSample>();
        if (values.Count == 0)
        {
            DrawLabel(dc, "Waiting for live samples…", new Point(plot.Left + 12, plot.Top + plot.Height / 2 - 8));
            return;
        }
        if (Metric == "Overview")
        {
            PlotSeries(dc, values, plot, "CPU", Brushes.BlueViolet);
            PlotSeries(dc, values, plot, "Memory", Brushes.DarkOrange);
            PlotSeries(dc, values, plot, "Disk", Brushes.DeepSkyBlue);
            PlotSeries(dc, values, plot, "GPU", Brushes.RoyalBlue);
        }
        else
        {
            PlotSeries(dc, values, plot, Metric, LineBrush);
        }

        if (compact) return;
        for (var row = 0; row <= 4; row++)
            DrawLabel(dc, $"{100 - 25 * row}%", new Point(0, plot.Top + plot.Height * row / 4 - 7));

        if (Metric == "Overview" && width >= 250)
        {
            DrawLabel(dc, values[0].Timestamp.LocalDateTime.ToString("HH:mm:ss"), new Point(plot.Left, plot.Bottom + 4));
            DrawLabel(dc, values[^1].Timestamp.LocalDateTime.ToString("HH:mm:ss"), new Point(plot.Right - 44, plot.Bottom + 4));
        }
    }

    private static void PlotSeries(DrawingContext dc, List<PerformanceSample> values, Rect plot, string metric, Brush brush)
    {
        var segment = new List<Point>();
        for (var index = 0; index < values.Count; index++)
        {
            var value = SelectValue(values[index], metric);
            if (value is null)
            {
                DrawSegment(dc, segment, brush);
                segment.Clear();
                continue;
            }
            var elapsed = (values[^1].Timestamp - values[0].Timestamp).TotalSeconds;
            var offset = (values[index].Timestamp - values[0].Timestamp).TotalSeconds;
            var x = plot.Left + (elapsed > 0 ? plot.Width * Math.Clamp(offset / elapsed, 0, 1) : 0);
            var y = plot.Bottom - plot.Height * Math.Clamp(value.Value / 100d, 0, 1);
            segment.Add(new Point(x, y));
        }
        DrawSegment(dc, segment, brush);
    }

    private static void DrawSegment(DrawingContext dc, List<Point> points, Brush brush)
    {
        if (points.Count == 0) return;
        if (points.Count == 1)
        {
            dc.DrawEllipse(brush, null, points[0], 1.8, 1.8);
            return;
        }
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(points[0], false, false);
            context.PolyLineTo(points.Skip(1).ToArray(), true, true);
        }
        dc.DrawGeometry(null, new Pen(brush, 1.8) { LineJoin = PenLineJoin.Round }, geometry);
    }

    private static double? SelectValue(PerformanceSample sample, string metric) => metric switch
    {
        "Battery" => sample.BatteryPercent,
        "Memory" => sample.MemoryUsagePercent,
        "Disk" => sample.DiskActivePercent,
        "GPU" => sample.GpuUsagePercent,
        _ => sample.CpuUsagePercent
    };

    private static void DrawLabel(DrawingContext dc, string text, Point point) => dc.DrawText(new FormattedText(text, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 10, new SolidColorBrush(Color.FromRgb(102, 112, 133)), 1), point);
}
