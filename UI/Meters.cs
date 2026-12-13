using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DynamicIsland.UI;

public sealed class RingMeter : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(RingMeter), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty TrackProperty = DependencyProperty.Register(
        nameof(Track), typeof(Brush), typeof(RingMeter), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(RingMeter), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ThicknessProperty = DependencyProperty.Register(
        nameof(Thickness), typeof(double), typeof(RingMeter), new FrameworkPropertyMetadata(5.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty HudProperty = DependencyProperty.Register(
        nameof(Hud), typeof(bool), typeof(RingMeter), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public Brush? Track { get => (Brush?)GetValue(TrackProperty); set => SetValue(TrackProperty, value); }
    public Brush? Fill { get => (Brush?)GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public double Thickness { get => (double)GetValue(ThicknessProperty); set => SetValue(ThicknessProperty, value); }

    /// <summary>Draws the meter as a HUD dial: tick marks, a segmented arc and a marker at its end.</summary>
    public bool Hud { get => (bool)GetValue(HudProperty); set => SetValue(HudProperty, value); }

    public void Animate(double to) =>
        BeginAnimation(ValueProperty, new DoubleAnimation(Math.Clamp(to, 0, 100), TimeSpan.FromMilliseconds(450))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        });

    protected override void OnRender(DrawingContext dc)
    {
        if (Hud)
        {
            RenderHud(dc);
            return;
        }
        double t = Thickness;
        double r = (Math.Min(ActualWidth, ActualHeight) - t) / 2;
        if (r <= 0) return;
        var c = new Point(ActualWidth / 2, ActualHeight / 2);

        if (Track != null) dc.DrawEllipse(null, new Pen(Track, t * 0.55), c, r, r);

        double share = Math.Clamp(Value, 0, 100) / 100;
        if (Fill == null || share <= 0.004) return;
        var pen = new Pen(Fill, t) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        if (share >= 0.999)
        {
            dc.DrawEllipse(null, pen, c, r, r);
            return;
        }
        double angle = share * 2 * Math.PI;
        var end = new Point(c.X + r * Math.Sin(angle), c.Y - r * Math.Cos(angle));
        var arc = new StreamGeometry();
        using (StreamGeometryContext g = arc.Open())
        {
            g.BeginFigure(new Point(c.X, c.Y - r), false, false);
            g.ArcTo(end, new Size(r, r), 0, share > 0.5, SweepDirection.Clockwise, true, true);
        }
        arc.Freeze();
        dc.DrawGeometry(null, pen, arc);
    }

    private void RenderHud(DrawingContext dc)
    {
        double outer = Math.Min(ActualWidth, ActualHeight) / 2;
        double t = Thickness;
        double r = outer - 6 - t / 2;
        if (r <= 0) return;
        var c = new Point(ActualWidth / 2, ActualHeight / 2);

        const int ticks = 48;
        var minor = Track != null ? new Pen(Track, 1) : null;
        var major = Fill != null ? new Pen(Fill, 1.4) : minor;
        for (int i = 0; i < ticks; i++)
        {
            bool cardinal = i % (ticks / 4) == 0;
            Pen? tick = cardinal ? major : minor;
            if (tick == null) continue;
            double a = i * 2 * Math.PI / ticks;
            double inner = outer - (cardinal ? 4.5 : 2.5);
            dc.DrawLine(tick, At(c, outer - 0.5, a), At(c, inner, a));
        }

        const int segments = 30;
        double period = 2 * Math.PI * r / segments;
        var dashes = new DashStyle(new[] { period * 0.66 / t, period * 0.34 / t }, 0);
        if (Track != null) dc.DrawGeometry(null, new Pen(Track, t) { DashStyle = dashes, DashCap = PenLineCap.Flat }, Arc(c, r, 0.99999));

        double share = Math.Clamp(Value, 0, 100) / 100;
        if (Fill == null || share <= 0.004) return;
        dc.DrawGeometry(null, new Pen(Fill, t) { DashStyle = dashes, DashCap = PenLineCap.Flat }, Arc(c, r, Math.Min(share, 0.99999)));
        Point tip = At(c, r, share * 2 * Math.PI);
        dc.DrawEllipse(Fill, null, tip, t * 0.62, t * 0.62);
        dc.DrawEllipse(Brushes.White, null, tip, t * 0.26, t * 0.26);
    }

    private static Point At(Point c, double r, double angle) => new(c.X + r * Math.Sin(angle), c.Y - r * Math.Cos(angle));

    private static Geometry Arc(Point c, double r, double share)
    {
        var arc = new StreamGeometry();
        using (StreamGeometryContext g = arc.Open())
        {
            g.BeginFigure(new Point(c.X, c.Y - r), false, false);
            g.ArcTo(At(c, r, share * 2 * Math.PI), new Size(r, r), 0, share > 0.5, SweepDirection.Clockwise, true, true);
        }
        arc.Freeze();
        return arc;
    }
}

public sealed class Sparkline : FrameworkElement
{
    private const int Capacity = 30;
    private readonly List<double> _values = new();

    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(Sparkline), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush? Stroke { get => (Brush?)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }

    /// <summary>Shades the area under the line and marks the newest value, like a telemetry chart.</summary>
    public bool Hud { get; set; }

    public double Max { get; set; }

    public double Floor { get; set; } = 1;

    public void Push(double value)
    {
        _values.Add(Math.Max(0, value));
        if (_values.Count > Capacity) _values.RemoveAt(0);
        InvalidateVisual();
    }

    public void Clear()
    {
        _values.Clear();
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (Stroke == null || w <= 0 || h <= 0) return;

        const double pad = 1.5;
        double baseline = h - pad;
        var faint = new Pen(Stroke, 1) { DashStyle = new DashStyle(new double[] { 1, 4 }, 0) };
        dc.PushOpacity(0.35);
        dc.DrawLine(faint, new Point(0, baseline), new Point(w, baseline));
        dc.Pop();
        if (_values.Count < 2) return;

        double top = Max > 0 ? Max : Math.Max(Floor, _values.Max());
        double step = w / (Capacity - 1);
        double x0 = w - step * (_values.Count - 1);
        Point At(int i) => new(x0 + step * i, baseline - Math.Min(1, _values[i] / top) * (h - 2 * pad));

        var line = new StreamGeometry();
        using (StreamGeometryContext g = line.Open())
        {
            g.BeginFigure(At(0), false, false);
            for (int i = 1; i < _values.Count; i++) g.LineTo(At(i), true, true);
        }
        line.Freeze();
        if (Hud)
        {
            var area = new StreamGeometry();
            using (StreamGeometryContext g = area.Open())
            {
                g.BeginFigure(new Point(At(0).X, baseline), true, true);
                for (int i = 0; i < _values.Count; i++) g.LineTo(At(i), false, false);
                g.LineTo(new Point(At(_values.Count - 1).X, baseline), false, false);
            }
            area.Freeze();
            dc.PushOpacity(0.22);
            dc.DrawGeometry(Stroke, null, area);
            dc.Pop();
            dc.DrawEllipse(Stroke, null, At(_values.Count - 1), 1.9, 1.9);
        }
        dc.DrawGeometry(null, new Pen(Stroke, 1.6)
        {
            LineJoin = PenLineJoin.Round,
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
        }, line);
    }
}
