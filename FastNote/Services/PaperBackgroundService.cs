using System;
using System.Windows;
using System.Windows.Media;
using FastNote.Models;

namespace FastNote.Services;

public static class PaperBackgroundService
{
    public static Brush Create(PaperTemplate template)
    {
        return template switch
        {
            PaperTemplate.Grid => CreateGridBrush(),
            PaperTemplate.Ruled => CreateRuledBrush(),
            PaperTemplate.Cornell => CreateCornellBrush(),
            _ => Brushes.White
        };
    }

    private static Brush CreateGridBrush()
    {
        var drawing = new GeometryDrawing(
            Brushes.White,
            null,
            new RectangleGeometry(new Rect(0, 0, 28, 28)));

        var lines = new GeometryGroup();
        lines.Children.Add(new LineGeometry(new Point(0, 0), new Point(28, 0)));
        lines.Children.Add(new LineGeometry(new Point(0, 0), new Point(0, 28)));

        var overlay = new GeometryDrawing(
            null,
            new Pen(new SolidColorBrush(Color.FromRgb(224, 232, 244)), 0.6),
            lines);

        var group = new DrawingGroup();
        group.Children.Add(drawing);
        group.Children.Add(overlay);

        return new DrawingBrush(group)
        {
            Viewport = new Rect(0, 0, 28, 28),
            ViewportUnits = BrushMappingMode.Absolute,
            TileMode = TileMode.Tile,
            Stretch = Stretch.None
        };
    }

    private static Brush CreateRuledBrush()
    {
        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(0, 0, 1, 36))));

        var lines = new GeometryGroup();
        lines.Children.Add(new LineGeometry(new Point(0, 0), new Point(1600, 0)));

        group.Children.Add(new GeometryDrawing(
            null,
            new Pen(new SolidColorBrush(Color.FromRgb(186, 206, 235)), 0.8),
            lines));

        return new DrawingBrush(group)
        {
            Viewport = new Rect(0, 0, 1600, 36),
            ViewportUnits = BrushMappingMode.Absolute,
            TileMode = TileMode.Tile,
            Stretch = Stretch.None
        };
    }

    private static Brush CreateCornellBrush()
    {
        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing(Brushes.WhiteSmoke, null, new RectangleGeometry(new Rect(0, 0, 1400, 2000))));

        var linePen = new Pen(new SolidColorBrush(Color.FromRgb(173, 188, 214)), 1.0);
        var redPen = new Pen(new SolidColorBrush(Color.FromRgb(205, 86, 86)), 1.2);

        group.Children.Add(new GeometryDrawing(null, linePen,
            new LineGeometry(new Point(0, 120), new Point(1400, 120))));

        group.Children.Add(new GeometryDrawing(null, redPen,
            new LineGeometry(new Point(250, 120), new Point(250, 2000))));

        for (var y = 160; y <= 1960; y += 34)
        {
            group.Children.Add(new GeometryDrawing(null, linePen,
                new LineGeometry(new Point(250, y), new Point(1400, y))));
        }

        return new DrawingBrush(group)
        {
            Stretch = Stretch.Fill
        };
    }
}
