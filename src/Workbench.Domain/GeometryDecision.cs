namespace Workbench.Domain;

public enum GeometryGestureKind
{
    Extend,
    Finish,
    Cancel,
    Stop,
    Select,
    Drag,
    Paste,
    Pointer
}

public readonly record struct GeometryGesture(GeometryGestureKind Kind);

public enum GeometryOutcome
{
    ExtendDraft,
    CommitDraft,
    AbandonDraft,
    EndRecording,
    ChangeSelection,
    TemporaryDragWindow,
    Paste,
    SnapHoverRubberBand
}

public readonly record struct GeometryFacts(
    GeometryToolFact Tool,
    GeometryDraftFact Draft,
    GeometrySelectionFact Selection,
    GeometryPointerFact Pointer);

public static class GeometryDecision
{
    public static GeometryOutcome Decide(GeometryGesture gesture, GeometryFacts facts)
    {
        switch (gesture.Kind)
        {
            case GeometryGestureKind.Pointer:
                return GeometryOutcome.SnapHoverRubberBand;
            case GeometryGestureKind.Paste:
                return GeometryOutcome.Paste;
            case GeometryGestureKind.Drag:
                return GeometryOutcome.TemporaryDragWindow;
            case GeometryGestureKind.Select:
                return GeometryOutcome.ChangeSelection;
            case GeometryGestureKind.Extend:
                if (facts.Tool.Armed || facts.Draft.Open)
                    return GeometryOutcome.ExtendDraft;
                return GeometryOutcome.ChangeSelection;
            case GeometryGestureKind.Finish:
                if (facts.Draft.Open && facts.Draft.Points.Count >= 2)
                    return GeometryOutcome.CommitDraft;
                return GeometryOutcome.SnapHoverRubberBand;
            case GeometryGestureKind.Cancel:
                if (facts.Draft.Open || facts.Tool.Armed || facts.Draft.InstanceId.Length > 0)
                    return GeometryOutcome.AbandonDraft;
                return GeometryOutcome.ChangeSelection;
            case GeometryGestureKind.Stop:
                return GeometryOutcome.EndRecording;
            default:
                throw new ArgumentOutOfRangeException(nameof(gesture));
        }
    }
}
