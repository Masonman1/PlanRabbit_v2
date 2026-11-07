using System.Windows.Input;
using System.Windows.Threading;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const long GuideDwellMilliseconds = 400;
    private const double GuideVertexPixels = 8;

    private GeometryPoint? _guideDwellVertex;
    private long _guideDwellStartMs;
    private bool _guideDwellArmed;
    private DispatcherTimer? _guideDwellTimer;

    public List<GeometryPoint> Guidelines { get; } = new();

    public void GeometryGuide(double x, double y, long timeMs)
    {
        if (ArmedToolId != LinearToolId || !VertexSnap || !TryGuideVertex(x, y, out var vertex))
            ResetGuideDwell();
        else if (_guideDwellVertex is not GeometryPoint dwelling || dwelling != vertex)
        {
            _guideDwellVertex = vertex;
            _guideDwellStartMs = timeMs;
            _guideDwellArmed = false;
        }
        else if (!_guideDwellArmed && timeMs - _guideDwellStartMs >= GuideDwellMilliseconds)
        {
            _guideDwellArmed = true;
            if (!Guidelines.Contains(vertex))
            {
                if (Guidelines.Count == 2)
                    Guidelines.RemoveAt(0);

                Guidelines.Add(vertex);
            }
        }

        ScheduleGuideDwell();
    }

    private void ScheduleGuideDwell()
    {
        if (_guideDwellVertex is null || _guideDwellArmed)
        {
            _guideDwellTimer?.Stop();
            return;
        }

        var elapsed = Environment.TickCount64 - _guideDwellStartMs;
        var remaining = GuideDwellMilliseconds - elapsed;
        if (remaining < 1)
            remaining = 1;

        _guideDwellTimer ??= new DispatcherTimer(DispatcherPriority.Input);
        _guideDwellTimer.Stop();
        _guideDwellTimer.Interval = TimeSpan.FromMilliseconds(remaining);
        _guideDwellTimer.Tick -= OnGuideDwellTick;
        _guideDwellTimer.Tick += OnGuideDwellTick;
        _guideDwellTimer.Start();
    }

    private void OnGuideDwellTick(object? sender, EventArgs e)
    {
        _guideDwellTimer?.Stop();
        ApplyRecordPointer(Mouse.GetPosition(this));
    }

    private void ResetGuideDwell()
    {
        _guideDwellVertex = null;
        _guideDwellArmed = false;
    }

    private bool TryGuideVertex(double x, double y, out GeometryPoint vertex)
    {
        ReadCalibrateView(out var scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            scale = 1;

        GeometryPoint? nearest = null;
        var nearestDistance = double.PositiveInfinity;

        foreach (var section in Sections)
        {
            foreach (var point in section.Points)
            {
                var dx = point.X - x;
                var dy = point.Y - y;
                var distance = Math.Sqrt((dx * dx) + (dy * dy)) * scale;
                if (!double.IsFinite(distance) || distance >= nearestDistance)
                    continue;

                nearestDistance = distance;
                nearest = point;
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
