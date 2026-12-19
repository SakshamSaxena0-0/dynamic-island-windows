using System;
using System.Windows;
using System.Windows.Media;

namespace DynamicIsland.UI;

/// <summary>A box that is either rounded (Cut = 0) or has its top-left and bottom-right corners cut off, HUD style.</summary>
public sealed class Chamfer : FrameworkElement
{
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(Chamfer), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(Chamfer), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty CutProperty = DependencyProperty.Register(
        nameof(Cut), typeof(double), typeof(Chamfer), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty RadiusProperty = DependencyProperty.Register(
        nameof(Radius), typeof(double), typeof(Chamfer), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush? Fill { get => (Brush?)GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public Brush? Stroke { get => (Brush?)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
    public double Cut { get => (double)GetValue(CutProperty); set => SetValue(CutProperty, value); }
    public double Radius { get => (double)GetValue(RadiusProperty); set => SetValue(RadiusProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;
        Pen? pen = Stroke != null ? new Pen(Stroke, 1) : null;
        double inset = pen != null ? 0.5 : 0;
        var box = new Rect(inset, inset, Math.Max(0, w - 2 * inset), Math.Max(0, h - 2 * inset));

        if (Cut <= 0)
        {
            double r = Math.Min(Radius, Math.Min(box.Width, box.Height) / 2);
            dc.DrawRoundedRectangle(Fill, pen, box, r, r);
            return;
        }

        double c = Math.Min(Cut, Math.Min(box.Width, box.Height) / 3);
        var shape = new StreamGeometry();
        using (StreamGeometryContext g = shape.Open())
        {
            g.BeginFigure(new Point(box.Left + c, box.Top), Fill != null, true);
            g.LineTo(new Point(box.Right, box.Top), true, true);
            g.LineTo(new Point(box.Right, box.Bottom - c), true, true);
            g.LineTo(new Point(box.Right - c, box.Bottom), true, true);
            g.LineTo(new Point(box.Left, box.Bottom), true, true);
            g.LineTo(new Point(box.Left, box.Top + c), true, true);
        }
        shape.Freeze();
        dc.DrawGeometry(Fill, pen, shape);
    }
}
