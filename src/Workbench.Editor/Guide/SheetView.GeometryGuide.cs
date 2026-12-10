using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const long GuideDwellMilliseconds = 400;

    private GeometryPoint? _guideDwellVertex;
    private long _guideDwellStartMs;
    private bool _guideDwellArmed;
    private DispatcherTimer? _guideDwellTimer;
    public List<GeometryPoint> Guidelines { get; } = new();

    public void GeometryGuide(double x, double y, long timeMs)
    {
        if (!VertexSnap)
            ClearGuidelines();
        else if (!DwellVertex(x, y, out var vertex))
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
                {
                    var dropped = Guidelines[0];
                    Guidelines.RemoveAt(0);
                    UnplugGuideline(dropped);
                }

                Guidelines.Add(vertex);
                PlugGuideline(vertex);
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

    public void ClearGuidelines()
    {
        Guidelines.Clear();
        _snapCandidates.RemoveAll(candidate => candidate.Kind == SnapCandidateKind.Guideline);
        _snapBuild.RemoveAll(candidate => candidate.Kind == SnapCandidateKind.Guideline);
        ResetGuideDwell();
        _guideDwellTimer?.Stop();
    }

    private bool DwellVertex(double x, double y, out GeometryPoint vertex)
    {
        var winner = SnapWinner(x, y);
        foreach (var candidate in SnapCandidates)
        {
            if (candidate.Kind == SnapCandidateKind.Vertex && candidate.Start == winner)
            {
                vertex = winner;
                return true;
            }
        }

        vertex = default;
        return false;
    }
}
