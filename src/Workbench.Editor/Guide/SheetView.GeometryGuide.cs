using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const long GuideDwellMilliseconds = 400;
    private const double GuideVertexPixels = 10;

    private GeometryPoint? _guideDwellVertex;
    private long _guideDwellStartMs;
    private bool _guideDwellArmed;

    public List<GeometryPoint> Guidelines { get; } = new();

    public void GeometryGuide(double x, double y, long timeMs)
    {
        if (ArmedToolId != LinearToolId || !VertexSnap)
        {
            ResetGuideDwell();
            return;
        }

        if (!TryGuideVertex(x, y, out var vertex))
        {
            ResetGuideDwell();
            return;
        }

        if (_guideDwellVertex is not GeometryPoint dwelling || dwelling != vertex)
        {
            _guideDwellVertex = vertex;
            _guideDwellStartMs = timeMs;
            _guideDwellArmed = false;
            return;
        }

        if (_guideDwellArmed || timeMs - _guideDwellStartMs < GuideDwellMilliseconds)
            return;

        _guideDwellArmed = true;
        if (Guidelines.Contains(vertex))
            return;

        if (Guidelines.Count == 2)
            Guidelines.RemoveAt(0);

        Guidelines.Add(vertex);
    }

    private void ResetGuideDwell()
    {
        _guideDwellVertex = null;
        _guideDwellArmed = false;
    }

    private bool TryGuideVertex(double x, double y, out GeometryPoint vertex)
    {
        GeometryPoint? nearest = null;
        var nearestDistance = double.PositiveInfinity;

        foreach (var section in Sections)
        {
            foreach (var point in section.Points)
            {
                var dx = point.X - x;
                var dy = point.Y - y;
                var distance = Math.Sqrt((dx * dx) + (dy * dy));
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = point;
                }
            }
        }

        if (nearest is GeometryPoint found && nearestDistance <= GuideVertexPixels)
        {
            vertex = found;
            return true;
        }

        vertex = default;
        return false;
    }
}
