using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private enum GestureSource
    {
        None,
        Pointer,
        Move,
        Press,
        Release,
        Lost,
        FinishKey,
        FinishClick,
        Escape,
        AddLine,
        AddLineApply,
        ArcKey,
        Delete,
        StopButton,
        CancelCall,
        Paste,
        DoubleClick,
        Right,
        Instance
    }

    private bool _modeMoveHooked;

    private Window? _modeKeyWindow;

    private GestureSource _gestureSource;

    private Point _gestureView;

    private MouseEventArgs? _gestureMove;

    private MouseButtonEventArgs? _gestureMouse;

    private string _stopInstanceId = "";

    private string _instanceSelectId = "";

    private bool _finishCircle;

    private bool _deferAddLine;

    private double _typedDistance;

    private double _typedAngle;

    private GeometryPoint? _droppedFinishPoint;

    private void EnsureModeMove()
    {
        if (_modeMoveHooked)
            return;

        _modeMoveHooked = true;
        AddHandler(PreviewMouseMoveEvent, new MouseEventHandler(OnGeometryMove), true);
        PreviewMouseLeftButtonDown += OnGeometryDown;
        PreviewMouseLeftButtonUp += OnGeometryUp;
        PreviewMouseRightButtonUp += OnGeometryRight;
        LostMouseCapture += OnGeometryLost;
        Loaded += OnGeometryLoaded;
        if (IsLoaded)
            OnGeometryLoaded(this, new RoutedEventArgs());
    }

    private void OnGeometryLoaded(object sender, RoutedEventArgs e)
    {
        var window = Window.GetWindow(this);
        if (window is null || ReferenceEquals(window, _modeKeyWindow))
            return;

        if (_modeKeyWindow is not null)
            _modeKeyWindow.PreviewKeyDown -= OnGeometryKey;

        _modeKeyWindow = window;
        _modeKeyWindow.PreviewKeyDown += OnGeometryKey;
    }

    private GeometryOutcome Dispatch(GeometryGestureKind kind, GeometryFacts facts)
    {
        var outcome = GeometryDecision.Decide(new GeometryGesture(kind), facts);
        _gesture = Carry(facts);
        try
        {
            if (_droppedFinishPoint is GeometryPoint dropped)
                UnplugRecordingPoint(dropped);

            Apply(outcome);
        }
        finally
        {
            var carry = _gesture;
            _gesture = null;
            if (carry is not null)
                StoreFacts(carry.DraftFact(), carry.Selection, carry.Pointer);
        }

        InvalidateOverlay();
        if (_deferAddLine)
        {
            _deferAddLine = false;
            if (AddLineDialog.TryShow(Window.GetWindow(this), out var distance, out var angle))
            {
                _typedDistance = distance;
                _typedAngle = angle;
                _gestureSource = GestureSource.AddLineApply;
                return Dispatch(GeometryGestureKind.Extend, ReadFacts());
            }
        }

        return outcome;
    }

    private void Apply(GeometryOutcome outcome)
    {
        switch (outcome)
        {
            case GeometryOutcome.ExtendDraft:
                ApplyExtend();
                break;
            case GeometryOutcome.CommitDraft:
                ApplyCommit();
                break;
            case GeometryOutcome.AbandonDraft:
                ApplyAbandon();
                break;
            case GeometryOutcome.EndRecording:
                ApplyEndRecording();
                break;
            case GeometryOutcome.ChangeSelection:
                ApplyChangeSelection();
                break;
            case GeometryOutcome.TemporaryDragWindow:
                ApplyDrag();
                break;
            case GeometryOutcome.Paste:
                if (_gestureMouse is MouseButtonEventArgs paste)
                    GeometryPasteClick(paste, _pastePageId);
                break;
            case GeometryOutcome.SnapHoverRubberBand:
                ApplySnap();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(outcome));
        }
    }

    private void ApplyExtend()
    {
        if (_gestureSource == GestureSource.AddLine)
        {
            _deferAddLine = true;
            return;
        }

        if (_gestureSource == GestureSource.AddLineApply)
        {
            GeometryRecordTyped(RecordInstanceId, CurrentDraft().PageId, _typedDistance, _typedAngle);
            return;
        }

        if (_gestureSource == GestureSource.ArcKey)
        {
            StartArc();
            return;
        }

        if (_gestureMouse is not MouseButtonEventArgs mouse)
            return;

        var page = ToPage(mouse.GetPosition(this));
        if (_arcPhase != 0 && !_circleClosed)
            GeometryRecordArc(page.X, page.Y);
        else if (DraftKind == BoxKind)
            GeometryRecordBox(page.X, page.Y);
        else if (!_circleClosed)
            GeometryRecordClick(page.X, page.Y);

        var view = mouse.GetPosition(this);
        var pointer = ToPage(view);
        GeometryRecordMove(pointer.X, pointer.Y, view.X, view.Y);
        BeginLiveOverlay();
    }

    private void ApplyCommit()
    {
        if (_finishCircle)
            _circleClosed = true;

        CommitDraftEffect();
    }

    private void ApplyAbandon()
    {
        DisarmWindowTool();
        ClearDraftKeepKind();
        ClearRubber();
        ResetArcScratch();
        SetSelection(GeometrySelectionFact.Empty);
        if (_gestureSource != GestureSource.Escape)
            return;

        CancelVertexDrag();
        GeometrySelectWindowClear();
        EscapeSideEffects();
    }

    private void ApplyEndRecording()
    {
        var draft = CurrentDraft();
        if (ReadPhase() == GeometryPhase.Recording
            && draft.InstanceId.Length > 0
            && string.Equals(draft.InstanceId, _stopInstanceId, StringComparison.Ordinal)
            && !CommitDraftEffect())
            return;

        DisarmWindowTool();
        ClearDraftKeepKind();
        ClearRubber();
        ResetArcScratch();
        SetSelection(GeometrySelectionFact.Empty);
    }

    private void ApplyChangeSelection()
    {
        if (_gestureSource is GestureSource.Escape or GestureSource.CancelCall)
        {
            ApplyIdleClear();
            if (_gestureSource == GestureSource.Escape)
                EscapeSideEffects();
            return;
        }

        if (_gestureSource == GestureSource.Delete)
        {
            GeometryDeleteKey();
            return;
        }

        if (_gestureSource == GestureSource.Instance)
        {
            ApplyInstanceSelect(_instanceSelectId);
            return;
        }

        if (_gestureSource == GestureSource.DoubleClick && _gestureMouse is MouseButtonEventArgs click)
        {
            ApplyIdleDoubleClick(click);
            return;
        }

        if (_gestureSource == GestureSource.Right && _gestureMouse is MouseButtonEventArgs right)
        {
            OnVertexContextUp(this, right);
            OnEdgeContextUp(this, right);
            return;
        }

        if (_gestureSource == GestureSource.Release && _gestureMouse is MouseButtonEventArgs up)
        {
            OnSelectClickUp(this, up);
            return;
        }

        if (_gestureSource == GestureSource.Press && _gestureMouse is MouseButtonEventArgs press)
            ApplySelectPress(press);
    }

    private void ApplyDrag()
    {
        if (_gestureSource == GestureSource.Move)
        {
            ApplyLivePointer();
            if (_gestureMove is MouseEventArgs move && VertexDragLive)
                OnVertexDragMove(this, move);
            return;
        }

        if (_gestureSource == GestureSource.Lost)
        {
            if (_gestureMove is MouseEventArgs lost)
            {
                OnSelectClickLost(this, lost);
                OnSelectWindowLost(this, lost);
                OnVertexDragLost(this, lost);
            }

            OnSectionMoveLost(this, _gestureMove ?? new MouseEventArgs(Mouse.PrimaryDevice, 0));
            return;
        }

        if (_gestureMouse is not MouseButtonEventArgs mouse)
            return;

        if (_gestureSource == GestureSource.Release)
        {
            OnSectionMoveUp(this, mouse);
            OnSelectClickUp(this, mouse);
            OnSelectWindowUp(this, mouse);
            OnVertexDragUp(this, mouse);
            return;
        }

        ApplyDragPress(mouse);
    }

    private void ApplySnap()
    {
        if (_gestureSource is GestureSource.Pointer or GestureSource.FinishClick or GestureSource.Move)
            ApplyLivePointer();
    }

    private void ApplyLivePointer()
    {
        var page = ToPage(_gestureView);
        GeometryRecordMove(page.X, page.Y, _gestureView.X, _gestureView.Y);
        BeginLiveOverlay();
    }

    private void ApplyDragPress(MouseButtonEventArgs e)
    {
        var page = ToPage(e.GetPosition(this));
        if ((Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt)
        {
            OnSectionMoveDown(this, e);
            return;
        }

        if (HitDragVertex(page.X, page.Y, out _, out _))
        {
            GeometrySelectClick(page.X, page.Y);
            OnVertexDragDown(this, e);
            return;
        }

        OnSelectClick(this, e);
        OnSelectWindowDown(this, e);
    }

    private void ApplySelectPress(MouseButtonEventArgs e)
    {
        OnSelectControlClick(this, e);
        OnSelectShiftClick(this, e);
        OnSelectClick(this, e);
    }

    private void ApplyIdleDoubleClick(MouseButtonEventArgs e)
    {
        var page = ToPage(e.GetPosition(this));
        if (GeometryPointEdit(page.X, page.Y))
        {
            e.Handled = true;
            return;
        }

        if (GeometryPointInsert(page.X, page.Y))
            e.Handled = true;
    }

    private void ApplyIdleClear()
    {
        SetSelection(GeometrySelectionFact.Empty);
        CancelVertexDrag();
        GeometrySelectWindowClear();
    }

    private void ApplyInstanceSelect(string instanceId)
    {
        var chosen = new List<GeometrySection>();
        if (instanceId.Length > 0)
        {
            foreach (var section in Sections)
            {
                if (string.Equals(section.InstanceId, instanceId, StringComparison.Ordinal))
                    chosen.Add(section);
            }
        }

        SetSelection(SelectionFactFrom(chosen));
        InvalidateOverlay();
    }

    private void EscapeSideEffects()
    {
        GeometryPasteCancel();
        ClearGuidelines();
        var view = Mouse.GetPosition(this);
        var page = ToPage(view);
        GeometryRecordMove(page.X, page.Y, view.X, view.Y);
        Dispatcher.BeginInvoke(DispatcherPriority.Background, ClearGuidelines);
    }

    private void OnGeometryKey(object sender, KeyEventArgs e)
    {
        if (e.Handled || !IsActiveSheet())
            return;

        if (e.Key == Key.Escape && !e.IsRepeat)
        {
            _gestureSource = GestureSource.Escape;
            Dispatch(GeometryGestureKind.Cancel, ReadFacts());
            e.Handled = true;
            return;
        }

        if (e.IsRepeat || Keyboard.Modifiers != ModifierKeys.None)
            return;

        if (e.Key != Key.Enter || Keyboard.FocusedElement is TextBoxBase)
            return;

        if (CommitToolExtension())
        {
            e.Handled = true;
            return;
        }

        var facts = ReadFacts();
        if (!CanFreehandFinish(facts))
            return;

        _gestureSource = GestureSource.FinishKey;
        var outcome = Dispatch(GeometryGestureKind.Finish, facts);
        if (outcome == GeometryOutcome.CommitDraft)
            e.Handled = true;
    }

    private void OnGeometryDown(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || e.ChangedButton != MouseButton.Left)
            return;

        var view = e.GetPosition(this);
        if (_calibrating || OnLegendOverlay(view))
            return;

        _gestureMouse = e;
        _gestureView = view;
        if (_paste is { Armed: true } && e.ClickCount == 1 && !_overlayScaling)
        {
            _gestureSource = GestureSource.Paste;
            Dispatch(GeometryGestureKind.Paste, ReadFacts());
            return;
        }

        var facts = ReadFacts();
        var idle = !facts.Tool.Armed && !facts.Draft.Open;
        var page = ToPage(view);
        if (facts.Tool.Armed && DraftKind == BoxKind && facts.Draft.Points.Count == 1)
        {
            _gestureSource = GestureSource.Press;
            if (TryProjectBox(facts, page.X, page.Y, out var projected))
            {
                Dispatch(GeometryGestureKind.Finish, projected);
                ClearGuidelines();
            }
            else
                Dispatch(GeometryGestureKind.Finish, facts);
            e.Handled = true;
            return;
        }

        if (facts.Tool.Armed
            && _arcPhase == ArcEndPhase
            && !_circleClosed
            && ArcEndHitsStart(page.X, page.Y))
        {
            _finishCircle = true;
            _gestureSource = GestureSource.Press;
            Dispatch(GeometryGestureKind.Finish, facts);
            _finishCircle = false;
            e.Handled = true;
            return;
        }

        if (e.ClickCount >= 2 && CommitToolExtension())
        {
            e.Handled = true;
            return;
        }

        if (e.ClickCount >= 2 && CanFreehandFinish(facts))
        {
            var projected = ProjectDrop(facts, out var dropped);
            _droppedFinishPoint = dropped;
            _gestureSource = GestureSource.FinishClick;
            Dispatch(GeometryGestureKind.Finish, projected);
            _droppedFinishPoint = null;
            e.Handled = true;
            return;
        }

        if (e.ClickCount >= 2 && idle)
        {
            _gestureSource = GestureSource.DoubleClick;
            Dispatch(GeometryGestureKind.Select, facts);
            return;
        }

        if (!idle && !_circleClosed && (_arcPhase != 0 || DraftKind == BoxKind || facts.Tool.Armed || facts.Draft.Open))
        {
            _gestureSource = GestureSource.Press;
            Dispatch(GeometryGestureKind.Extend, facts);
            e.Handled = true;
            return;
        }

        if (!idle)
            return;

        _gestureSource = GestureSource.Press;
        Dispatch(IdlePressKind(page.X, page.Y), facts);
    }

    private void OnGeometryUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        _gestureMouse = e;
        _gestureView = e.GetPosition(this);
        if (_sectionMoveActive || VertexDragLive || _selectWindowDown)
        {
            _gestureSource = GestureSource.Release;
            Dispatch(GeometryGestureKind.Drag, ReadFacts());
            return;
        }

        if (!_selectClickOpen)
            return;

        _gestureSource = GestureSource.Release;
        Dispatch(GeometryGestureKind.Select, ReadFacts());
    }

    private void OnGeometryRight(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || e.ChangedButton != MouseButton.Right || _calibrating)
            return;

        var facts = ReadFacts();
        if (facts.Tool.Armed || facts.Draft.Open)
            return;

        _gestureMouse = e;
        _gestureSource = GestureSource.Right;
        Dispatch(GeometryGestureKind.Select, facts);
    }

    private void OnGeometryMove(object sender, MouseEventArgs e)
    {
        var view = e.GetPosition(this);
        TrackCrosshair(view);
        _gestureView = view;
        _gestureMove = e;
        if (VertexDragLive || _selectWindowDown || _sectionMoveActive)
        {
            _gestureSource = GestureSource.Move;
            Dispatch(GeometryGestureKind.Drag, ReadFacts());
        }
        else
        {
            _gestureSource = GestureSource.Pointer;
            Dispatch(GeometryGestureKind.Pointer, ReadFacts());
        }

        MoveToolGhost(view);
    }

    private void OnGeometryLost(object sender, MouseEventArgs e)
    {
        if (!_sectionMoveActive && !VertexDragLive && !_selectWindowDown && !_selectClickOpen)
            return;

        _gestureMove = e;
        _gestureSource = GestureSource.Lost;
        Dispatch(GeometryGestureKind.Drag, ReadFacts());
    }

    private GeometryGestureKind IdlePressKind(double x, double y)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt && HitSelectedSection(x, y))
            return GeometryGestureKind.Drag;

        if (Keyboard.Modifiers == ModifierKeys.Control || Keyboard.Modifiers == ModifierKeys.Shift)
            return GeometryGestureKind.Select;

        if (HitDragVertex(x, y, out _, out _))
            return GeometryGestureKind.Drag;

        if (TryNearestSection(x, y, out _))
            return GeometryGestureKind.Select;

        return GeometryGestureKind.Drag;
    }

    private bool CanFreehandFinish(GeometryFacts facts)
    {
        if (_calibrating || _arcPhase != 0 || _circleClosed)
            return false;

        if (facts.Draft.Kind == BoxKind)
            return false;

        return facts.Tool.Armed;
    }

    private bool TryProjectBox(GeometryFacts facts, double x, double y, out GeometryFacts projected)
    {
        projected = facts;
        if (facts.Draft.Points.Count != 1 || !double.IsFinite(x) || !double.IsFinite(y))
            return false;

        var corner = BoxCorner(x, y);
        var box = new GeometrySection();
        if (!WriteBox(box, facts.Draft.Points[0], corner))
            return false;

        var points = new List<GeometryPoint>(facts.Draft.Points)
        {
            new GeometryPoint(0, facts.Draft.Points.Count, corner.X, corner.Y)
        };
        projected = facts with
        {
            Draft = new GeometryDraftFact(true, points, facts.Draft.Kind, facts.Draft.InstanceId, facts.Draft.PageId),
            Pointer = new GeometryPointerFact(facts.Pointer.ViewX, facts.Pointer.ViewY, new GeometrySnapResult(false, 0, 0))
        };
        return true;
    }

    private GeometryFacts ProjectDrop(GeometryFacts facts, out GeometryPoint? dropped)
    {
        dropped = null;
        var points = new List<GeometryPoint>(facts.Draft.Points);
        if (!DropDuplicate(points, out var point))
            return facts;

        dropped = point;
        return facts with
        {
            Draft = new GeometryDraftFact(
                points.Count > 0,
                points,
                facts.Draft.Kind,
                facts.Draft.InstanceId,
                facts.Draft.PageId)
        };
    }

    public GeometryOutcome OpenAddLine()
    {
        if (!IsActiveSheet())
            return GeometryOutcome.SnapHoverRubberBand;

        _gestureSource = GestureSource.AddLine;
        return Dispatch(GeometryGestureKind.Extend, ReadFacts());
    }

    public void SelectInstanceSections(string instanceId)
    {
        _instanceSelectId = instanceId ?? "";
        _gestureSource = GestureSource.Instance;
        Dispatch(GeometryGestureKind.Select, ReadFacts());
    }
}
