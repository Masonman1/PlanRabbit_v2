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

    private readonly List<SnapCandidate> _snapStored = new();

    private readonly List<SnapCandidate> _snapLive = new();

    private readonly List<SnapCandidate> _snapLiveApplied = new();

    private readonly List<SnapCandidate> _snapDragPrev = new();

    private readonly List<SnapCandidate> _snapBuild = new();

    private bool _snapCandidatesOpen;

    private bool _snapPublishedVertex;

    private GeometryPoint _snapDragLive;

    private GeometryPoint? _dragSnapLive;

    public IReadOnlyList<SnapCandidate> SnapCandidates => _snapCandidates;

    private void RebuildSnapCandidates()
    {
        _snapDragPrev.Clear();
        NotePaintedSections();
        _snapCandidatesOpen = false;
        _snapStored.Clear();
        _snapStored.AddRange(_snapBuild);
        _snapBuild.Clear();
        PublishSnapCandidates();
        RememberDraggedSection();
    }

    private void BeginSnapCandidates()
    {
        _snapBuild.Clear();
        _dragSnapLive = null;
        _snapCandidatesOpen = true;
    }

    private void CommitSnapCandidates()
    {
        var liveSame = SameSnapList(_snapLive, _snapLiveApplied);
        if (!liveSame)
        {
            _snapLiveApplied.Clear();
            _snapLiveApplied.AddRange(_snapLive);
        }

        _snapLive.Clear();
        if (liveSame && _snapPublishedVertex == VertexSnap)
            return;

        PublishSnapCandidates();
    }

    private void PublishSnapCandidates()
    {
        _snapCandidates.Clear();
        _snapPublishedVertex = VertexSnap;
        if (!VertexSnap)
            return;

        _snapCandidates.AddRange(_snapStored);
        foreach (var candidate in _snapLiveApplied)
        {
            if (candidate.Kind != SnapCandidateKind.Guideline)
                _snapCandidates.Add(candidate);
        }

        foreach (var origin in Guidelines)
        {
            _snapCandidates.Add(new SnapCandidate(
                SnapCandidateKind.Guideline,
                origin,
                default,
                default));
        }
    }

    private void RefreshDraggedSection()
    {
        if (!_vertexDragActive || _vertexDragSection is not GeometrySection section)
        {
            _snapDragPrev.Clear();
            return;
        }

        if (!DraggingSectionPoint(section))
            return;

        if (_snapDragPrev.Count > 0 && _liveDragPoint == _snapDragLive && _liveDragCorners is null)
            return;

        foreach (var candidate in _snapDragPrev)
        {
            RemoveOneSnap(_snapStored, candidate);
            RemoveOneSnap(_snapCandidates, candidate);
        }

        _snapCandidatesOpen = true;
        _snapBuild.Clear();
        _dragSnapLive = null;
        NoteSectionSnap(section);
        _snapCandidatesOpen = false;
        _snapDragPrev.Clear();
        foreach (var candidate in _snapBuild)
        {
            if (candidate.Kind == SnapCandidateKind.Vertex && _snapStored.Contains(candidate))
            {
                _snapDragPrev.Add(candidate);
                continue;
            }

            _snapStored.Add(candidate);
            if (VertexSnap)
                _snapCandidates.Add(candidate);

            _snapDragPrev.Add(candidate);
        }

        _snapBuild.Clear();
        _snapDragLive = _liveDragPoint;
    }

    private void RememberDraggedSection()
    {
        _snapDragPrev.Clear();
        if (!_vertexDragActive || _vertexDragSection is not GeometrySection section)
            return;

        _snapCandidatesOpen = true;
        _snapBuild.Clear();
        _dragSnapLive = null;
        NoteSectionSnap(section);
        _snapCandidatesOpen = false;
        _snapDragPrev.AddRange(_snapBuild);
        _snapBuild.Clear();
        _snapDragLive = _liveDragPoint;
    }

    private void NoteSectionSnap(GeometrySection section)
    {
        if (section.Points.Count < 2)
            return;

        var points = section.Points;
        foreach (var step in GeometryLength.Walk(points, section.EdgeFlags, section.Closed))
        {
            if (step.Arc)
            {
                NoteArcEdge(
                    DragPoint(section, step.Edge),
                    DragPoint(section, step.Edge + 1),
                    DragPoint(section, step.Edge + 2));
                continue;
            }

            var endIndex = step.Edge + 1 < points.Count ? step.Edge + 1 : 0;
            var start = DragPoint(section, step.Edge);
            var end = DragPoint(section, endIndex);
            NoteSnapVertex(start);
            NoteSnapVertex(end);
            NoteSnapEdge(start, end);
        }
    }

    private static bool SameSnapList(List<SnapCandidate> left, List<SnapCandidate> right)
    {
        if (left.Count != right.Count)
            return false;

        for (var i = 0; i < left.Count; i++)
        {
            if (left[i] != right[i])
                return false;
        }

        return true;
    }

    private static void RemoveOneSnap(List<SnapCandidate> list, SnapCandidate candidate)
    {
        var index = list.IndexOf(candidate);
        if (index >= 0)
            list.RemoveAt(index);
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

    private void ReleaseDragVertex(GeometrySection section, GeometryPoint point)
    {
        var index = section.PointIndex(point);
        if (index < 0)
            return;

        var stored = section.Points[index];
        RemoveSnapVertex(_snapCandidates, stored);
        RemoveSnapVertex(_snapStored, stored);
        RemoveSnapVertex(_snapBuild, stored);
        RemoveSnapVertex(_snapLive, stored);
        RemoveSnapVertex(_snapLiveApplied, stored);
        RemoveSnapVertex(_snapDragPrev, stored);
    }

    private static void RemoveSnapVertex(List<SnapCandidate> list, GeometryPoint stored)
    {
        list.RemoveAll(candidate =>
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
            var index = _vertexDragSection.PointIndex(_vertexDragPoint);
            var points = _vertexDragSection.Points;
            if (index >= 0 && index < points.Count && points[index] == point)
                return true;
        }

        return _dragSnapLive is GeometryPoint live && live == point;
    }

    private void AddSnapCandidate(SnapCandidate candidate)
    {
        var dest = _snapCandidatesOpen ? _snapBuild : _snapLive;
        if (candidate.Kind is SnapCandidateKind.Vertex or SnapCandidateKind.Guideline
            && (dest.Contains(candidate) || (!_snapCandidatesOpen && _snapStored.Contains(candidate))))
        {
            return;
        }

        dest.Add(candidate);
    }

    private void PlugRecordingPoint(GeometryPoint point)
    {
        AddPublished(new SnapCandidate(SnapCandidateKind.Vertex, point, default, default));
    }

    private void PlugRecordingEdge(GeometryPoint start, GeometryPoint end)
    {
        AddPublished(new SnapCandidate(SnapCandidateKind.Edge, start, end, default));
    }

    private void UnplugRecordingPoint(GeometryPoint point)
    {
        if (Draft.Points.Contains(point))
            return;

        _snapCandidates.RemoveAll(candidate =>
            (candidate.Kind == SnapCandidateKind.Vertex && candidate.Start == point)
            || (candidate.Kind == SnapCandidateKind.Edge
                && (candidate.Start == point || candidate.End == point)));
    }

    private void PlugGuideline(GeometryPoint origin)
    {
        AddPublished(new SnapCandidate(SnapCandidateKind.Guideline, origin, default, default));
    }

    private void UnplugGuideline(GeometryPoint origin)
    {
        _snapCandidates.RemoveAll(candidate =>
            candidate.Kind == SnapCandidateKind.Guideline && candidate.Start == origin);
    }

    private void AddPublished(SnapCandidate candidate)
    {
        if (!VertexSnap || _snapCandidates.Contains(candidate))
            return;

        _snapCandidates.Add(candidate);
    }
}
