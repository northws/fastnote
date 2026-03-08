using System;
using System.Linq;
using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;

namespace FastNote.Services;

public sealed class InkShapeService
{
    public bool TryConvertToShape(Stroke rawStroke, out Stroke? normalizedStroke)
    {
        normalizedStroke = null;

        var points = rawStroke.StylusPoints.Select(p => new Point(p.X, p.Y)).ToArray();
        if (points.Length < 8)
        {
            return false;
        }

        if (LooksLikeLine(points))
        {
            normalizedStroke = BuildLine(rawStroke, points[0], points[^1]);
            return true;
        }

        if (!IsClosed(points))
        {
            return false;
        }

        var bounds = rawStroke.GetBounds();
        if (bounds.Width < 25 || bounds.Height < 25)
        {
            return false;
        }

        normalizedStroke = LooksLikeRectangle(points, bounds)
            ? BuildRectangle(rawStroke, bounds)
            : BuildEllipse(rawStroke, bounds);

        return true;
    }

    private static bool LooksLikeLine(Point[] points)
    {
        var start = points[0];
        var end = points[^1];
        var baseLength = (end - start).Length;

        if (baseLength < 35)
        {
            return false;
        }

        var maxDistance = points.Max(point => DistanceToSegment(point, start, end));
        return maxDistance < 8;
    }

    private static bool IsClosed(Point[] points)
    {
        var diagonal = (points.Max(p => p.X) - points.Min(p => p.X)) + (points.Max(p => p.Y) - points.Min(p => p.Y));
        return (points[^1] - points[0]).Length <= Math.Max(14, diagonal * 0.08);
    }

    private static bool LooksLikeRectangle(Point[] points, Rect bounds)
    {
        var tolerance = Math.Max(8, Math.Min(bounds.Width, bounds.Height) * 0.18);
        var edgeHits = 0;

        foreach (var point in points)
        {
            var nearLeft = Math.Abs(point.X - bounds.Left) < tolerance;
            var nearRight = Math.Abs(point.X - bounds.Right) < tolerance;
            var nearTop = Math.Abs(point.Y - bounds.Top) < tolerance;
            var nearBottom = Math.Abs(point.Y - bounds.Bottom) < tolerance;

            if (nearLeft || nearRight || nearTop || nearBottom)
            {
                edgeHits++;
            }
        }

        return edgeHits > points.Length * 0.78;
    }

    private static Stroke BuildLine(Stroke source, Point start, Point end)
    {
        var stylusPoints = new StylusPointCollection
        {
            new StylusPoint(start.X, start.Y),
            new StylusPoint(end.X, end.Y)
        };

        return CloneWithAttributes(source, stylusPoints);
    }

    private static Stroke BuildRectangle(Stroke source, Rect bounds)
    {
        var points = new StylusPointCollection
        {
            new StylusPoint(bounds.Left, bounds.Top),
            new StylusPoint(bounds.Right, bounds.Top),
            new StylusPoint(bounds.Right, bounds.Bottom),
            new StylusPoint(bounds.Left, bounds.Bottom),
            new StylusPoint(bounds.Left, bounds.Top)
        };

        return CloneWithAttributes(source, points);
    }

    private static Stroke BuildEllipse(Stroke source, Rect bounds)
    {
        var points = new StylusPointCollection();
        var centerX = bounds.Left + bounds.Width / 2;
        var centerY = bounds.Top + bounds.Height / 2;
        var radiusX = bounds.Width / 2;
        var radiusY = bounds.Height / 2;

        for (var i = 0; i <= 40; i++)
        {
            var angle = i * (2 * Math.PI / 40);
            points.Add(new StylusPoint(
                centerX + radiusX * Math.Cos(angle),
                centerY + radiusY * Math.Sin(angle)));
        }

        return CloneWithAttributes(source, points);
    }

    private static Stroke CloneWithAttributes(Stroke source, StylusPointCollection points)
    {
        var stroke = new Stroke(points)
        {
            DrawingAttributes = source.DrawingAttributes.Clone()
        };

        return stroke;
    }

    private static double DistanceToSegment(Point point, Point start, Point end)
    {
        var segment = end - start;
        var lengthSquared = segment.X * segment.X + segment.Y * segment.Y;
        if (lengthSquared < 0.001)
        {
            return (point - start).Length;
        }

        var projection = ((point.X - start.X) * segment.X + (point.Y - start.Y) * segment.Y) / lengthSquared;
        projection = Math.Clamp(projection, 0, 1);

        var projected = new Point(start.X + projection * segment.X, start.Y + projection * segment.Y);
        return (point - projected).Length;
    }
}

