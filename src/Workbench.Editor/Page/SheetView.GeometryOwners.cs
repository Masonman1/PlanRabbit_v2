using System.Windows;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private sealed class GestureCarry
    {
        public List<GeometryPoint> Points { get; init; } = new();

        public string Kind { get; set; } = "";

        public string InstanceId { get; set; } = "";

        public string PageId { get; set; } = "";

        public GeometrySelectionFact Selection { get; set; } = GeometrySelectionFact.Empty;

        public GeometryPointerFact Pointer { get; set; }

        public GeometryDraftFact DraftFact()
        {
            return new GeometryDraftFact(Points.Count > 0, Points, Kind, InstanceId, PageId);
        }
    }

    private readonly GeometryDraftOwner _draftOwner = new();

    private readonly GeometrySelectionOwner _selectionOwner = new();

    private readonly GeometryPointerOwner _pointerOwner = new();

    private GestureCarry? _gesture;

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
        if (_gesture is GestureCarry carry)
            return carry.DraftFact();

        return _draftOwner.Current;
    }

    private GeometrySelectionFact CurrentSelection()
    {
        if (_gesture is GestureCarry carry)
            return carry.Selection;

        return _selectionOwner.Current;
    }

    private GeometryPointerFact CurrentPointer()
    {
        if (_gesture is GestureCarry carry)
            return carry.Pointer;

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
        var carry = _gesture ?? throw new InvalidOperationException("Draft point outside a gesture.");
        carry.Points.Add(new GeometryPoint(0, carry.Points.Count, point.X, point.Y));
    }

    private void SetRubber(GeometryPoint? point, double viewX, double viewY)
    {
        var snap = point is GeometryPoint hit
            ? new GeometrySnapResult(true, hit.X, hit.Y)
            : new GeometrySnapResult(false, 0, 0);
        var fact = new GeometryPointerFact(viewX, viewY, snap);
        if (_gesture is GestureCarry carry)
        {
            carry.Pointer = fact;
            return;
        }

        StoreFacts(CurrentDraft(), CurrentSelection(), fact);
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
        if (_gesture is GestureCarry carry)
        {
            carry.Selection = fact;
            return;
        }

        StoreFacts(CurrentDraft(), fact, CurrentPointer());
    }

    private void ClearDraftKeepKind()
    {
        var carry = _gesture ?? throw new InvalidOperationException("Draft clear outside a gesture.");
        carry.Points.Clear();
        carry.InstanceId = "";
        carry.PageId = "";
    }

    private void ClearDraftPoints()
    {
        var carry = _gesture ?? throw new InvalidOperationException("Draft clear outside a gesture.");
        carry.Points.Clear();
    }

    private void DisarmWindowTool()
    {
        if (Window.GetWindow(this) is MainWindow host)
            host.ArmedToolId = "";
    }

    private static GestureCarry Carry(GeometryFacts facts)
    {
        var points = new List<GeometryPoint>(facts.Draft.Points.Count);
        points.AddRange(facts.Draft.Points);
        return new GestureCarry
        {
            Points = points,
            Kind = facts.Draft.Kind,
            InstanceId = facts.Draft.InstanceId,
            PageId = facts.Draft.PageId,
            Selection = facts.Selection,
            Pointer = facts.Pointer
        };
    }
}
