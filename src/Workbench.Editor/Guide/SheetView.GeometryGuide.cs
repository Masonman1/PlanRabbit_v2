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
        if (!VertexSnap)
        {
            Guidelines.Clear();
            ClearSnapCandidates();
            ResetGuideDwell();
        }
        else if (!TryGuideVertex(x, y, out var vertex))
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
        var pageId = PageIdOfThisSheet();
        foreach (var section in Sections)
        {
            if (!GuideSectionOnPage(section, pageId))
                continue;

            NoteSectionGuideVertices(x, y, scale, section, ref nearest, ref nearestDistance);
        }

        NoteDraftGuideVertices(x, y, scale, ref nearest, ref nearestDistance);

        if (nearest is GeometryPoint found && nearestDistance <= GuideVertexPixels)
        {
            vertex = found;
            return true;
        }

        vertex = default;
        return false;
    }

    private static bool GuideSectionOnPage(GeometrySection section, string pageId)
    {
        if (pageId.Length == 0 || section.PageId.Length == 0)
            return true;

        return string.Equals(section.PageId, pageId, StringComparison.Ordinal);
    }

    private void NoteSectionGuideVertices(
        double x,
        double y,
        double scale,
        GeometrySection section,
        ref GeometryPoint? nearest,
        ref double nearestDistance)
    {
        if (TryStoredBox(section, out _))
        {
            NoteGuideVertex(x, y, scale, section.Points[0], ref nearest, ref nearestDistance);
            NoteGuideVertex(x, y, scale, section.Points[1], ref nearest, ref nearestDistance);
            NoteGuideVertex(x, y, scale, section.Points[2], ref nearest, ref nearestDistance);
            NoteGuideVertex(x, y, scale, section.Points[3], ref nearest, ref nearestDistance);
            return;
        }

        var points = section.Points;
        var index = 0;
        while (index < points.Count)
        {
            NoteGuideVertex(x, y, scale, points[index], ref nearest, ref nearestDistance);
            if (index + 2 < points.Count && ArcEdgePair(section.EdgeFlags, index))
                index += 2;
            else
                index++;
        }
    }

    private void NoteDraftGuideVertices(
        double x,
        double y,
        double scale,
        ref GeometryPoint? nearest,
        ref double nearestDistance)
    {
        var points = Draft.Points;
        if (DraftKind == BoxKind && points.Count >= 2)
        {
            var first = points[0];
            var opposite = points[1];
            NoteGuideVertex(x, y, scale, first, ref nearest, ref nearestDistance);
            NoteGuideVertex(x, y, scale, new GeometryPoint(opposite.X, first.Y), ref nearest, ref nearestDistance);
            NoteGuideVertex(x, y, scale, opposite, ref nearest, ref nearestDistance);
            NoteGuideVertex(x, y, scale, new GeometryPoint(first.X, opposite.Y), ref nearest, ref nearestDistance);
            return;
        }

        for (var i = 0; i < points.Count; i++)
        {
            if (DraftGuideThrough(i))
                continue;

            NoteGuideVertex(x, y, scale, points[i], ref nearest, ref nearestDistance);
        }
    }

    private bool DraftGuideThrough(int index)
    {
        var points = Draft.Points;
        if (index < 0 || index >= points.Count)
            return false;

        if (_arcPhase == ArcEndPhase && index == points.Count - 1)
            return true;

        return index + 1 < points.Count && DraftPointEndsArc(index + 1);
    }

    private static void NoteGuideVertex(
        double x,
        double y,
        double scale,
        GeometryPoint point,
        ref GeometryPoint? nearest,
        ref double nearestDistance)
    {
        var dx = point.X - x;
        var dy = point.Y - y;
        var distance = Math.Sqrt((dx * dx) + (dy * dy)) * scale;
        if (!double.IsFinite(distance) || distance >= nearestDistance)
            return;

        nearestDistance = distance;
        nearest = point;
    }
}
