using System.Windows;
using System.Windows.Media;

namespace DynamicIsland.UI;

public static class CyberBrushes
{
    public static readonly Color Cyan = Color.FromRgb(0x22, 0xE5, 0xFF);
    public static readonly Color Green = Color.FromRgb(0x2B, 0xF5, 0x9A);
    public static readonly Color Red = Color.FromRgb(0xFF, 0x3D, 0x6E);
    public static readonly Color Amber = Color.FromRgb(0xFF, 0xB4, 0x2A);

    public static Brush Fill(Color baseColor, double opacity)
    {
        var brush = new LinearGradientBrush(new GradientStopCollection
        {
            new(ColorUtil.WithAlpha(ColorUtil.Blend(baseColor, Cyan, .10), opacity), 0),
            new(ColorUtil.WithAlpha(baseColor, opacity), .55),
            new(ColorUtil.WithAlpha(ColorUtil.Blend(baseColor, Colors.Black, .25), opacity), 1),
        }, new Point(0, 0), new Point(0, 1));
        brush.Freeze();
        return brush;
    }

    public static Brush Grid(Color line)
    {
        var pen = new Pen(new SolidColorBrush(ColorUtil.WithAlpha(line, 0.07)), 1);
        var drawing = new GeometryDrawing(null, pen, Geometry.Parse("M0,0.5 H14 M0.5,0 V14"));
        var brush = new DrawingBrush(drawing)
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, 14, 14),
            ViewportUnits = BrushMappingMode.Absolute,
            Viewbox = new Rect(0, 0, 14, 14),
            ViewboxUnits = BrushMappingMode.Absolute,
            Stretch = Stretch.None,
        };
        brush.Freeze();
        return brush;
    }
}
