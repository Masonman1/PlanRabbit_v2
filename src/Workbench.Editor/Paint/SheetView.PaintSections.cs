using System.Windows;
using System.Windows.Media;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public void PaintSections(DrawingContext drawingContext)
    {
        var plain = new Pen(Brushes.Black, 1);
        plain.Freeze();
        var chosen = new Pen(Brushes.Green, 1);
        chosen.Freeze();

        foreach (var section in Sections)
        {
            if (section.Points.Count < 2)
                continue;

            var pen = Selection.Contains(section) ? chosen : plain;
            if (!DraggingSectionPoint(section) && TryStoredBox(section, out var box))
            {
                drawingContext.DrawRectangle(null, pen, box);
                continue;
            }

            var index = 1;
            while (index < section.Points.Count)
            {
                if (index + 1 < section.Points.Count && ArcEdgePair(section.EdgeFlags, index - 1))
                {
                    DrawArcEdge(
                        drawingContext,
                        pen,
                        DragPoint(section, index - 1),
                        DragPoint(section, index),
                        DragPoint(section, index + 1));
                    index += 2;
                    continue;
                }

                var start = DragPoint(section, index - 1);
                var end = DragPoint(section, index);
                drawingContext.DrawLine(pen, new Point(start.X, start.Y), new Point(end.X, end.Y));
                index++;
            }
        }

        PaintSelectWindow(drawingContext);
    }

    private static bool TryStoredBox(GeometrySection section, out Rect rect)
    {
        rect = default;
        var points = section.Points;
        if (points.Count != 5 || section.EdgeFlags.Count != 0)
            return false;

        var first = points[0];
        var opposite = points[2];
        if (first.X == opposite.X || first.Y == opposite.Y)
            return false;

        if (points[1].X != opposite.X || points[1].Y != first.Y)
            return false;

        if (points[3].X != first.X || points[3].Y != opposite.Y)
            return false;

        if (points[4].X != first.X || points[4].Y != first.Y)
            return false;

        rect = new Rect(
            new Point(Math.Min(first.X, opposite.X), Math.Min(first.Y, opposite.Y)),
            new Point(Math.Max(first.X, opposite.X), Math.Max(first.Y, opposite.Y)));
        return true;
    }

    private void DrawArcEdge(
        DrawingContext drawingContext,
        Pen pen,
        GeometryPoint start,
        GeometryPoint through,
        GeometryPoint end)
    {
        if (start.X == end.X && start.Y == end.Y)
        {
            DrawFullCircle(drawingContext, pen, start, through);
            return;
        }

        if (!TryArcGeometry(start, through, end, out var geometry))
        {
            drawingContext.DrawLine(pen, new Point(start.X, start.Y), new Point(through.X, through.Y));
            drawingContext.DrawLine(pen, new Point(through.X, through.Y), new Point(end.X, end.Y));
            return;
        }

        drawingContext.DrawGeometry(null, pen, geometry);
    }

    private static bool ArcEdgePair(IReadOnlyList<bool> flags, int edge)
    {
        return edge >= 0 && edge + 1 < flags.Count && flags[edge] && flags[edge + 1];
    }

    private static void DrawFullCircle(
        DrawingContext drawingContext,
        Pen pen,
        GeometryPoint start,
        GeometryPoint through)
    {
        var dx = through.X - start.X;
        var dy = through.Y - start.Y;
        var diameter = Math.Sqrt((dx * dx) + (dy * dy));
        if (diameter <= 0 || !double.IsFinite(diameter))
            return;

        var radius = diameter / 2;
        drawingContext.DrawEllipse(
            null,
            pen,
            new Point((start.X + through.X) / 2, (start.Y + through.Y) / 2),
            radius,
            radius);
    }

    private static bool TryArcGeometry(
        GeometryPoint start,
        GeometryPoint through,
        GeometryPoint end,
        out PathGeometry geometry)
    {
        geometry = new PathGeometry();
        if (start.X == through.X && start.Y == through.Y)
            return false;

        if (through.X == end.X && through.Y == end.Y)
            return false;

        var d = 2 * ((start.X * (through.Y - end.Y))
            + (through.X * (end.Y - start.Y))
            + (end.X * (start.Y - through.Y)));
        if (!double.IsFinite(d) || Math.Abs(d) < 1e-6)
            return false;

        var startSq = (start.X * start.X) + (start.Y * start.Y);
        var throughSq = (through.X * through.X) + (through.Y * through.Y);
        var endSq = (end.X * end.X) + (end.Y * end.Y);
        var centerX = ((startSq * (through.Y - end.Y))
            + (throughSq * (end.Y - start.Y))
            + (endSq * (start.Y - through.Y))) / d;
        var centerY = ((startSq * (end.X - through.X))
            + (throughSq * (start.X - end.X))
            + (endSq * (through.X - start.X))) / d;
        var radiusX = start.X - centerX;
        var radiusY = start.Y - centerY;
        var radius = Math.Sqrt((radiusX * radiusX) + (radiusY * radiusY));
        if (radius <= 0 || !double.IsFinite(radius) || !double.IsFinite(centerX) || !double.IsFinite(centerY))
            return false;

        var startAngle = Math.Atan2(start.Y - centerY, start.X - centerX);
        var throughDelta = PositiveTurn(Math.Atan2(through.Y - centerY, through.X - centerX) - startAngle);
        var endDelta = PositiveTurn(Math.Atan2(end.Y - centerY, end.X - centerX) - startAngle);
        if (throughDelta == 0 || endDelta == 0)
            return false;

        SweepDirection direction;
        double arcDelta;
        if (throughDelta <= endDelta)
        {
            direction = SweepDirection.Clockwise;
            arcDelta = endDelta;
        }
        else
        {
            direction = SweepDirection.Counterclockwise;
            arcDelta = (Math.PI * 2) - endDelta;
        }

        var figure = new PathFigure
        {
            StartPoint = new Point(start.X, start.Y),
            IsClosed = false,
            IsFilled = false
        };
        figure.Segments.Add(new ArcSegment
        {
            Point = new Point(end.X, end.Y),
            Size = new Size(radius, radius),
            SweepDirection = direction,
            IsLargeArc = arcDelta > Math.PI
        });
        geometry.Figures.Add(figure);
        return true;
    }

    private static double PositiveTurn(double radians)
    {
        var turn = Math.PI * 2;
        var angle = radians % turn;
        if (angle < 0)
            angle += turn;

        return angle;
    }
}
