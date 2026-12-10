using System.Windows;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private readonly GeometryDraftOwner _draftOwner = new();

    private readonly GeometrySelectionOwner _selectionOwner = new();

    private readonly GeometryPointerOwner _pointerOwner = new();

    internal string RecordInstanceId => CurrentDraft().InstanceId;

    public string DraftKind => CurrentDraft().Kind;

    private void StoreFacts(
        GeometryDraftFact draft,
        GeometrySelectionFact selection,
        GeometryPointerFact pointer)
    {
        _draftOwner.Current = draft;
        _selectionOwner.Current = selection;
        _pointerOwner.Current = pointer;
    }

    private GeometryFacts ReadFacts()
    {
        var armed = Window.GetWindow(this) is MainWindow host && host.ArmedToolId.Length > 0;
        return new GeometryFacts(
            new GeometryToolFact(armed),
            CurrentDraft(),
            CurrentSelection(),
            CurrentPointer());
    }

    private GeometryPhase ReadPhase()
    {
        return GeometryPhaseRead.Read(ReadFacts());
    }

    private bool LinearToolOn()
    {
        return ReadPhase() != GeometryPhase.Idle;
    }

    private bool IsActiveSheet()
    {
        if (Window.GetWindow(this) is not MainWindow host)
            return true;

        return ReferenceEquals(host.Sheet, this);
    }

    private GeometryDraftFact CurrentDraft()
    {
        return _draftOwner.Current;
    }

    private GeometrySelectionFact CurrentSelection()
    {
        return _selectionOwner.Current;
    }

    private GeometryPointerFact CurrentPointer()
    {
        return _pointerOwner.Current;
    }

    private IReadOnlyList<GeometryPoint> DraftPoints => CurrentDraft().Points;

    private bool DraftHolds(GeometryPoint point)
    {
        foreach (var item in DraftPoints)
        {
            if (item.Equals(point))
                return true;
        }

        return false;
    }

    private void AppendDraftPoint(GeometryPoint point)
    {
        var draft = CurrentDraft();
        var points = new List<GeometryPoint>(draft.Points.Count + 1);
        points.AddRange(draft.Points);
        points.Add(new GeometryPoint(0, points.Count, point.X, point.Y));
        StoreFacts(
            new GeometryDraftFact(points.Count > 0, points, draft.Kind, draft.InstanceId, draft.PageId),
            CurrentSelection(),
            CurrentPointer());
    }

    private void SetRubber(GeometryPoint? point, double viewX, double viewY)
    {
        var snap = point is GeometryPoint hit
            ? new GeometrySnapResult(true, hit.X, hit.Y)
            : new GeometrySnapResult(false, 0, 0);
        StoreFacts(CurrentDraft(), CurrentSelection(), new GeometryPointerFact(viewX, viewY, snap));
    }

    private void ClearRubber()
    {
        var current = CurrentPointer();
        SetRubber(null, current.ViewX, current.ViewY);
    }

    private bool TryRubber(out GeometryPoint point)
    {
        var snap = CurrentPointer().Snap;
        if (!snap.Hit)
        {
            point = default;
            return false;
        }

        point = new GeometryPoint(0, 0, snap.PageX, snap.PageY);
        return true;
    }

    private void SetSelection(GeometrySelectionFact fact)
    {
        StoreFacts(CurrentDraft(), fact, CurrentPointer());
    }

    private void ClearDraftKeepKind()
    {
        var draft = CurrentDraft();
        StoreFacts(
            new GeometryDraftFact(false, Array.Empty<GeometryPoint>(), draft.Kind, "", ""),
            CurrentSelection(),
            CurrentPointer());
    }

    private void ClearDraftPoints()
    {
        var draft = CurrentDraft();
        StoreFacts(
            new GeometryDraftFact(false, Array.Empty<GeometryPoint>(), draft.Kind, draft.InstanceId, draft.PageId),
            CurrentSelection(),
            CurrentPointer());
    }

    private void DisarmWindowTool()
    {
        if (Window.GetWindow(this) is MainWindow host)
            host.ArmedToolId = "";
    }
}
