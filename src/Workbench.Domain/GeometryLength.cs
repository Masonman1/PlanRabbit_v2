namespace Workbench.Domain;

public static class GeometryLength
{
    public const double DotsPerInch = 200;

    public static double Feet(GeometrySection section, double feetPerPaperInch)
    {
        var points = section.Points;
        if (points.Count < 2)
            return 0;

        var flags = section.EdgeFlags;
        double paperInches = 0;
        foreach (var step in Walk(points, flags, section.Closed))
        {
            if (step.Arc)
            {
                paperInches += SweepInches(points[step.Edge], points[step.Edge + 1], points[step.Edge + 2]);
                continue;
            }

            var end = step.Edge + 1 < points.Count ? points[step.Edge + 1] : points[0];
            paperInches += ChordInches(points[step.Edge], end);
        }

        return paperInches * feetPerPaperInch;
    }

    public static EdgeWalk Walk(IReadOnlyList<GeometryPoint> points, IReadOnlyList<GeometryEdgeFlag> flags, bool closed = false)
    {
        return new EdgeWalk(points, flags, closed);
    }

    public static bool FlagAt(IReadOnlyList<GeometryEdgeFlag> flags, int ordinal)
    {
        foreach (var flag in flags)
        {
            if (flag.Ordinal == ordinal)
                return flag.Flag;
        }

        return false;
    }

    public static bool TryFlag(IReadOnlyList<GeometryEdgeFlag> flags, int ordinal, out GeometryEdgeFlag flag)
    {
        foreach (var item in flags)
        {
            if (item.Ordinal != ordinal)
                continue;

            flag = item;
            return true;
        }

        flag = default;
        return false;
    }

    public static bool ArcEdgePair(IReadOnlyList<GeometryEdgeFlag> flags, int edge)
    {
        return FlagAt(flags, edge) && FlagAt(flags, edge + 1);
    }

    public static bool TrySweep(
        double x,
        double y,
        GeometryPoint start,
        GeometryPoint through,
        GeometryPoint end,
        out GeometryPoint point,
        out int edgeOffset,
        out double along,
        out double distance)
    {
        point = default;
        edgeOffset = 0;
        along = 0;
        distance = double.PositiveInfinity;
        if (!TryRead(start, through, end, out var centerX, out var centerY, out var radius, out var startAngle, out var throughTurn, out var sweepTurn, out var clockwise))
            return false;

        if (!double.IsFinite(x) || !double.IsFinite(y))
            return true;

        var radialX = x - centerX;
        var radialY = y - centerY;
        var radial = Math.Sqrt((radialX * radialX) + (radialY * radialY));
        bool onSweep;
        double param;
        if (radial == 0 || !double.IsFinite(radial))
        {
            onSweep = true;
            param = sweepTurn / 2;
        }
        else
        {
            var pointTurn = PositiveTurn(Math.Atan2(radialY, radialX) - startAngle);
            onSweep = TryParam(pointTurn, sweepTurn, clockwise, out param);
        }

        if (!onSweep)
        {
            var startDistance = Span(x, y, start);
            var endDistance = Span(x, y, end);
            if (startDistance <= endDistance)
            {
                point = start;
                edgeOffset = 0;
                along = 0;
                distance = startDistance;
            }
            else
            {
                point = end;
                edgeOffset = 1;
                along = 1;
                distance = endDistance;
            }

            return true;
        }

        if (param <= 0)
        {
            point = start;
            edgeOffset = 0;
            along = 0;
            distance = Span(x, y, start);
            return true;
        }

        if (param >= sweepTurn)
        {
            point = end;
            edgeOffset = 1;
            along = 1;
            distance = Span(x, y, end);
            return true;
        }

        var throughParam = clockwise ? throughTurn : (Math.PI * 2) - throughTurn;
        if (throughParam > 0 && throughParam < sweepTurn && param > throughParam)
        {
            edgeOffset = 1;
            along = (param - throughParam) / (sweepTurn - throughParam);
        }
        else if (throughParam > 0 && throughParam < sweepTurn && param < throughParam)
        {
            edgeOffset = 0;
            along = param / throughParam;
        }
        else if (param == throughParam)
        {
            point = through;
            edgeOffset = 0;
            along = 1;
            distance = Span(x, y, through);
            return true;
        }
        else
        {
            edgeOffset = 0;
            along = param / sweepTurn;
        }

        point = PointAt(centerX, centerY, radius, startAngle, param, clockwise);
        distance = Span(x, y, point);
        return true;
    }

    private static double SweepInches(GeometryPoint start, GeometryPoint through, GeometryPoint end)
    {
        if (!TryRead(start, through, end, out _, out _, out var radius, out _, out _, out var sweepTurn, out _))
            return 0;

        return radius * sweepTurn / DotsPerInch;
    }

    private static double ChordInches(GeometryPoint start, GeometryPoint end)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        return Math.Sqrt((dx * dx) + (dy * dy)) / DotsPerInch;
    }

    public static bool TryRead(
        GeometryPoint start,
        GeometryPoint through,
        GeometryPoint end,
        out double centerX,
        out double centerY,
        out double radius,
        out double startAngle,
        out double throughTurn,
        out double sweepTurn,
        out bool clockwise)
    {
        centerX = 0;
        centerY = 0;
        radius = 0;
        startAngle = 0;
        throughTurn = 0;
        sweepTurn = 0;
        clockwise = false;
        if (!Finite(start) || !Finite(through) || !Finite(end))
            return false;

        if (start.X == end.X && start.Y == end.Y)
        {
            var dx = through.X - start.X;
            var dy = through.Y - start.Y;
            var diameter = Math.Sqrt((dx * dx) + (dy * dy));
            if (diameter <= 0 || !double.IsFinite(diameter))
                return false;

            centerX = (start.X + through.X) / 2;
            centerY = (start.Y + through.Y) / 2;
            radius = diameter / 2;
            startAngle = Math.Atan2(start.Y - centerY, start.X - centerX);
            throughTurn = PositiveTurn(Math.Atan2(through.Y - centerY, through.X - centerX) - startAngle);
            if (throughTurn == 0 || !double.IsFinite(throughTurn))
                return false;

            sweepTurn = Math.PI * 2;
            clockwise = true;
            return true;
        }

        if (start.X == through.X && start.Y == through.Y)
            return false;

        if (through.X == end.X && through.Y == end.Y)
            return false;

        var determinant = 2 * ((start.X * (through.Y - end.Y))
            + (through.X * (end.Y - start.Y))
            + (end.X * (start.Y - through.Y)));
        if (!double.IsFinite(determinant) || Math.Abs(determinant) < 1e-6)
            return false;

        var startSq = (start.X * start.X) + (start.Y * start.Y);
        var throughSq = (through.X * through.X) + (through.Y * through.Y);
        var endSq = (end.X * end.X) + (end.Y * end.Y);
        centerX = ((startSq * (through.Y - end.Y))
            + (throughSq * (end.Y - start.Y))
            + (endSq * (start.Y - through.Y))) / determinant;
        centerY = ((startSq * (end.X - through.X))
            + (throughSq * (start.X - end.X))
            + (endSq * (through.X - start.X))) / determinant;
        var radiusX = start.X - centerX;
        var radiusY = start.Y - centerY;
        radius = Math.Sqrt((radiusX * radiusX) + (radiusY * radiusY));
        if (radius <= 0 || !double.IsFinite(radius) || !double.IsFinite(centerX) || !double.IsFinite(centerY))
            return false;

        startAngle = Math.Atan2(start.Y - centerY, start.X - centerX);
        throughTurn = PositiveTurn(Math.Atan2(through.Y - centerY, through.X - centerX) - startAngle);
        var endTurn = PositiveTurn(Math.Atan2(end.Y - centerY, end.X - centerX) - startAngle);
        if (throughTurn == 0 || endTurn == 0)
            return false;

        if (throughTurn <= endTurn)
        {
            clockwise = true;
            sweepTurn = endTurn;
        }
        else
        {
            clockwise = false;
            sweepTurn = (Math.PI * 2) - endTurn;
        }

        return double.IsFinite(sweepTurn) && sweepTurn > 0;
    }

    public static bool TryParam(double pointTurn, double sweepTurn, bool clockwise, out double param)
    {
        var turn = Math.PI * 2;
        if (clockwise)
        {
            if (pointTurn <= sweepTurn || sweepTurn >= turn)
            {
                param = pointTurn;
                return true;
            }

            param = 0;
            return false;
        }

        var endTurn = turn - sweepTurn;
        if (pointTurn == 0 || pointTurn >= endTurn)
        {
            param = pointTurn == 0 ? 0 : turn - pointTurn;
            return true;
        }

        param = 0;
        return false;
    }

    public static GeometryPoint PointAt(
        double centerX,
        double centerY,
        double radius,
        double startAngle,
        double param,
        bool clockwise)
    {
        var angle = clockwise ? startAngle + param : startAngle - param;
        return new GeometryPoint(
            0,
            0,
            centerX + (radius * Math.Cos(angle)),
            centerY + (radius * Math.Sin(angle)));
    }

    public static double PositiveTurn(double radians)
    {
        var turn = Math.PI * 2;
        var angle = radians % turn;
        if (angle < 0)
            angle += turn;

        return angle;
    }

    private static double Span(double x, double y, GeometryPoint point)
    {
        var dx = x - point.X;
        var dy = y - point.Y;
        return Math.Sqrt((dx * dx) + (dy * dy));
    }

    private static bool Finite(GeometryPoint point)
    {
        return double.IsFinite(point.X) && double.IsFinite(point.Y);
    }

    public struct EdgeWalk
    {
        private readonly IReadOnlyList<GeometryPoint> _points;
        private readonly IReadOnlyList<GeometryEdgeFlag> _flags;
        private readonly bool _closed;
        private int _index;

        public EdgeWalk(IReadOnlyList<GeometryPoint> points, IReadOnlyList<GeometryEdgeFlag> flags, bool closed)
        {
            _points = points;
            _flags = flags;
            _closed = closed;
            _index = 0;
            Edge = 0;
            Arc = false;
        }

        public int Edge { get; private set; }

        public bool Arc { get; private set; }

        public EdgeWalk GetEnumerator()
        {
            return this;
        }

        public EdgeWalk Current => this;

        public bool MoveNext()
        {
            if (_index < _points.Count - 1)
            {
                Edge = _index;
                var ordinal = _points[_index].Ordinal;
                Arc = _index + 2 < _points.Count && ArcEdgePair(_flags, ordinal);
                _index += Arc ? 2 : 1;
                return true;
            }

            if (!_closed || _points.Count < 3 || _index != _points.Count - 1)
                return false;

            Edge = _points.Count - 1;
            Arc = false;
            _index = _points.Count;
            return true;
        }
    }
}
