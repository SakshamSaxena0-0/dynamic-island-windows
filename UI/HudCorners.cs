using System;
using System.Windows;
using System.Windows.Media;

namespace DynamicIsland.UI;

/// <summary>
/// HUD corner brackets that hug the island's rounded corners: each bracket bends along an arc
/// concentric with the shape's corner, so it follows the roundness setting and the morph.
/// </summary>
public sealed class HudCorners : FrameworkElement
{
    private const double Inset = 4, Arm = 7, Thickness = 1.5;

    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(HudCorners), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty RadiusProperty = DependencyProperty.Register(
        nameof(Radius), typeof(double), typeof(HudCorners), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty RimProperty = DependencyProperty.Register(
        nameof(Rim), typeof(double), typeof(HudCorners), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush? Stroke { get => (Brush?)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }

    /// <summary>The island's outer corner radius.</summary>
    public double Radius { get => (double)GetValue(RadiusProperty); set => SetValue(RadiusProperty, value); }

    /// <summary>The island's outline width; the content (and these brackets) sit inside it.</summary>
    public double Rim { get => (double)GetValue(RimProperty); set => SetValue(RimProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (Stroke == null || w <= 2 * Inset || h <= 2 * Inset) return;

        // Centre of the corner arc, measured from each edge of the content area.
        double c = Math.Max(Inset, Math.Min(Radius - Rim, Math.Min(w, h) / 2));
        double arc = c - Inset;
        double armX = Math.Max(0, Math.Min(Arm, w / 2 - c - 1));
        double armY = Math.Max(0, Math.Min(Arm, h / 2 - c - 1));

        var pen = new Pen(Stroke, Thickness) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat, LineJoin = PenLineJoin.Miter };
        var geometry = new StreamGeometry();
        using (StreamGeometryContext g = geometry.Open())
        {
            foreach ((bool right, bool bottom) in new[] { (false, false), (true, false), (false, true), (true, true) })
            {
                Point P(double x, double y) => new(right ? w - x : x, bottom ? h - y : y);
                g.BeginFigure(P(Inset, c + armY), false, false);
                g.LineTo(P(Inset, c), true, true);
                if (arc > 0.01)
                {
                    SweepDirection sweep = right ^ bottom ? SweepDirection.Counterclockwise : SweepDirection.Clockwise;
                    g.ArcTo(P(c, Inset), new Size(arc, arc), 0, false, sweep, true, true);
                }
                g.LineTo(P(c + armX, Inset), true, true);
            }
        }
        geometry.Freeze();
        dc.DrawGeometry(null, pen, geometry);
    }
}
