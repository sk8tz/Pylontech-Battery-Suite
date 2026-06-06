using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace PylonUpdater.App.Controls;

/// <summary>One named series for <see cref="SparklineChart"/>.</summary>
public sealed record ChartSeries(IReadOnlyList<double> Values, IBrush Brush, string Label, string Unit);

/// <summary>
/// A lightweight time-series line chart drawn natively with Avalonia's <see cref="DrawingContext"/>
/// (no third-party dependency). Supports one or more overlaid series (each normalised to its own
/// range so different units share the plot), a legend with latest values, an area fill for a single
/// series, and optional X-axis time-tick labels.
/// </summary>
public sealed class SparklineChart : Control
{
    public static readonly StyledProperty<IReadOnlyList<ChartSeries>?> SeriesProperty =
        AvaloniaProperty.Register<SparklineChart, IReadOnlyList<ChartSeries>?>(nameof(Series));

    public static readonly StyledProperty<IReadOnlyList<DateTime>?> TimestampsProperty =
        AvaloniaProperty.Register<SparklineChart, IReadOnlyList<DateTime>?>(nameof(Timestamps));

    static SparklineChart() => AffectsRender<SparklineChart>(SeriesProperty, TimestampsProperty);

    public IReadOnlyList<ChartSeries>? Series
    {
        get => GetValue(SeriesProperty);
        set => SetValue(SeriesProperty, value);
    }

    public IReadOnlyList<DateTime>? Timestamps
    {
        get => GetValue(TimestampsProperty);
        set => SetValue(TimestampsProperty, value);
    }

    public override void Render(DrawingContext ctx)
    {
        base.Render(ctx);
        Rect b = Bounds;
        double w = b.Width, h = b.Height;
        if (w <= 8 || h <= 8) return;

        var series = Series;
        bool multi = series is { Count: > 1 };
        double padTop = multi ? 26 : 14;
        double padBottom = 18;
        double padLeft = 4;
        double padRight = multi ? 8 : 48;

        var axisPen = new Pen(new SolidColorBrush(Color.FromArgb(40, 128, 128, 128)), 1);
        ctx.DrawLine(axisPen, new Point(0, h - padBottom), new Point(w, h - padBottom));
        ctx.DrawLine(axisPen, new Point(0, padTop), new Point(w, padTop));

        if (series is null || series.Count == 0) return;
        int count = series.Max(s => s.Values.Count);
        if (count < 2) return;

        double plotW = w - padLeft - padRight;
        double plotH = (h - padBottom) - padTop;
        double stepX = plotW / (count - 1);

        // each series normalised to its own min/max
        double legendX = padLeft + 2;
        for (int si = 0; si < series.Count; si++)
        {
            var s = series[si];
            var vals = s.Values;
            if (vals.Count < 2) continue;
            double min = double.MaxValue, max = double.MinValue;
            foreach (double v in vals) { if (v < min) min = v; if (v > max) max = v; }
            double range = max - min;
            if (range < 1e-9) { min -= 1; max += 1; range = max - min; }

            Point Map(int i) => new(padLeft + i * stepX, padTop + plotH * (1 - (vals[i] - min) / range));

            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                g.BeginFigure(Map(0), false);
                for (int i = 1; i < vals.Count; i++) g.LineTo(Map(i));
                g.EndFigure(false);
            }

            Color sc = (s.Brush as ISolidColorBrush)?.Color ?? Colors.SteelBlue;

            // modern gradient area: line colour near the curve → transparent at the time axis
            double baseY = padTop + plotH;
            var area = new StreamGeometry();
            using (var g = area.Open())
            {
                g.BeginFigure(new Point(padLeft, baseY), true);
                for (int i = 0; i < vals.Count; i++) g.LineTo(Map(i));
                g.LineTo(new Point(padLeft + (vals.Count - 1) * stepX, baseY));
                g.EndFigure(true);
            }
            byte topAlpha = multi ? (byte)0x40 : (byte)0x73;
            var gradient = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.FromArgb(topAlpha, sc.R, sc.G, sc.B), 0),
                    new GradientStop(Color.FromArgb(20, sc.R, sc.G, sc.B), 0.65),
                    new GradientStop(Color.FromArgb(0, sc.R, sc.G, sc.B), 1)
                }
            };
            ctx.DrawGeometry(gradient, null, area);

            if (!multi)
            {
                var label = new SolidColorBrush(Color.FromArgb(160, 128, 128, 128));
                DrawText(ctx, $"{max:0.##}{s.Unit}", new Point(w - padRight + 4, padTop - 8), label);
                DrawText(ctx, $"{min:0.##}{s.Unit}", new Point(w - padRight + 4, h - padBottom - 12), label);
            }

            ctx.DrawGeometry(null, new Pen(s.Brush, 2), geo);
            var last = Map(vals.Count - 1);
            ctx.DrawEllipse(s.Brush, null, last, 3, 3);

            // legend (multi) / latest value (single)
            string latest = $"{vals[^1]:0.##}{s.Unit}";
            if (multi)
            {
                ctx.DrawEllipse(s.Brush, null, new Point(legendX + 5, padTop - 14), 4, 4);
                var ft = Text($"{s.Label} {latest}", s.Brush);
                ctx.DrawText(ft, new Point(legendX + 14, padTop - 22));
                legendX += 14 + ft.Width + 16;
            }
            else
            {
                DrawText(ctx, latest, new Point(w - padRight + 4, last.Y - 8), s.Brush);
            }
        }

        // X-axis time ticks
        var times = Timestamps;
        if (times is { Count: > 1 })
        {
            var tickBrush = new SolidColorBrush(Color.FromArgb(150, 128, 128, 128));
            int n = Math.Min(times.Count, count);
            foreach (int i in new[] { 0, n / 2, n - 1 })
            {
                if (i < 0 || i >= times.Count) continue;
                double x = padLeft + i * stepX;
                var ft = Text(times[i].ToString("HH:mm:ss", CultureInfo.InvariantCulture), tickBrush);
                double tx = Math.Clamp(x - ft.Width / 2, 0, w - ft.Width);
                ctx.DrawText(ft, new Point(tx, h - padBottom + 2));
            }
        }
    }

    private static FormattedText Text(string text, IBrush brush) =>
        new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface.Default, 11, brush);

    private static void DrawText(DrawingContext ctx, string text, Point at, IBrush brush) =>
        ctx.DrawText(Text(text, brush), at);
}
