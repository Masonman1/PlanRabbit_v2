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

    private bool _snapCandidatesOpen;

    public IReadOnlyList<SnapCandidate> SnapCandidates
    {
        get
        {
            if (!VertexSnap)
                ClearSnapCandidates();

            return _snapCandidates;
        }
    }

    private void BeginSnapCandidates()
    {
        _snapCandidates.Clear();
        _snapCandidatesOpen = VertexSnap;
    }

    private void ClearSnapCandidates()
    {
        _snapCandidates.Clear();
        _snapCandidatesOpen = false;
    }

    private void NoteArmedGuidelines()
    {
        foreach (var origin in Guidelines)
            NoteSnapGuideline(origin);
    }

    private void NoteSnapVertex(GeometryPoint point)
    {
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

    private void AddSnapCandidate(SnapCandidate candidate)
    {
        if (!_snapCandidatesOpen)
            return;

        if ((candidate.Kind is SnapCandidateKind.Vertex or SnapCandidateKind.Guideline)
            && _snapCandidates.Contains(candidate))
        {
            return;
        }

        _snapCandidates.Add(candidate);
    }
}
