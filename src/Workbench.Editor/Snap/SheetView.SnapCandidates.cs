using Workbench.Domain;

namespace Workbench.Editor;

public enum SnapCandidateKind
{
    Vertex,
    Edge,
    Arc,
    Guideline
}

public readonly record struct SnapCandidate(
    SnapCandidateKind Kind,
    GeometryPoint Start,
    GeometryPoint End,
    GeometryPoint Through);

public partial class SheetView
{
    private readonly List<SnapCandidate> _snapCandidates = new();

    private readonly List<SnapCandidate> _snapBuild = new();

    private bool _snapCandidatesOpen;

    private GeometryPoint? _dragSnapLive;

    public IReadOnlyList<SnapCandidate> SnapCandidates => _snapCandidates;

    private void BeginSnapCandidates()
    {
        _snapBuild.Clear();
        _dragSnapLive = null;
        _snapCandidatesOpen = VertexSnap;
    }

    private void CommitSnapCandidates()
    {
        _snapCandidates.Clear();
        _snapCandidates.AddRange(_snapBuild);
        _snapBuild.Clear();
    }

    private void NoteArmedGuidelines()
    {
        foreach (var origin in Guidelines)
            NoteSnapGuideline(origin);

        CommitSnapCandidates();
    }

    private void NoteSnapVertex(GeometryPoint point)
    {
        if (DragPointHeld(point))
            return;

        AddSnapCandidate(new SnapCandidate(SnapCandidateKind.Vertex, point, default, default));
    }

    private void NoteSnapEdge(GeometryPoint start, GeometryPoint end)
    {
        AddSnapCandidate(new SnapCandidate(SnapCandidateKind.Edge, start, end, default));
    }

    private void NoteSnapArc(GeometryPoint start, GeometryPoint through, GeometryPoint end)
    {
        AddSnapCandidate(new SnapCandidate(SnapCandidateKind.Arc, start, end, through));
    }

    private void NoteSnapGuideline(GeometryPoint origin)
    {
        AddSnapCandidate(new SnapCandidate(SnapCandidateKind.Guideline, origin, default, default));
    }

    private void ReleaseDragVertex(GeometrySection section, int index)
    {
        if (index < 0 || index >= section.Points.Count)
            return;

        var stored = section.Points[index];
        _snapCandidates.RemoveAll(candidate =>
            candidate.Kind == SnapCandidateKind.Vertex && candidate.Start == stored);
        _snapBuild.RemoveAll(candidate =>
            candidate.Kind == SnapCandidateKind.Vertex && candidate.Start == stored);
    }

    private void HoldLiveDragPoint(GeometryPoint snapped)
    {
        _dragSnapLive = null;
        foreach (var candidate in _snapCandidates)
        {
            if (candidate.Kind == SnapCandidateKind.Vertex && candidate.Start == snapped)
                return;
        }

        _dragSnapLive = snapped;
    }

    private bool DragPointHeld(GeometryPoint point)
    {
        if (_vertexDragSection is not null && DraggingSectionPoint(_vertexDragSection))
        {
            var index = _vertexDragIndex;
            var points = _vertexDragSection.Points;
            if (index >= 0 && index < points.Count && points[index] == point)
                return true;
        }

        return _dragSnapLive is GeometryPoint live && live == point;
    }

    private void AddSnapCandidate(SnapCandidate candidate)
    {
        if (!_snapCandidatesOpen)
            return;

        if ((candidate.Kind is SnapCandidateKind.Vertex or SnapCandidateKind.Guideline)
            && _snapBuild.Contains(candidate))
        {
            return;
        }

        _snapBuild.Add(candidate);
    }
}
