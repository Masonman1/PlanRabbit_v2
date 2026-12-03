using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Workbench.Editor;

public partial class SheetView
{
    private enum SheetMode
    {
        Idle,
        Armed,
        Recording,
        VertexDrag,
        SelectWindow
    }

    private SheetMode _mode = SheetMode.Idle;

    private bool _modeMoveHooked;

    private Window? _modeKeyWindow;

    private bool _vertexDragActive => _mode == SheetMode.VertexDrag;

    private bool _selectWindowDown
    {
        get => _mode == SheetMode.SelectWindow;
        set
        {
            if (value)
            {
                _mode = SheetMode.SelectWindow;
                return;
            }

            if (_mode != SheetMode.SelectWindow)
                return;

            _mode = SheetMode.Idle;
            NoteDraftMode();
        }
    }

    private void EnsureModeMove()
    {
        if (_modeMoveHooked)
            return;

        _modeMoveHooked = true;
        AddHandler(PreviewMouseMoveEvent, new MouseEventHandler(OnModeMouseMove), true);
        PreviewMouseLeftButtonDown += OnModeClick;
        PreviewMouseLeftButtonUp += OnModeUp;
        LostMouseCapture += OnModeLost;
        Loaded += OnModeLoaded;
        if (IsLoaded)
            OnModeLoaded(this, new RoutedEventArgs());
    }

    private void OnModeLoaded(object sender, RoutedEventArgs e)
    {
        var window = Window.GetWindow(this);
        if (window is null || ReferenceEquals(window, _modeKeyWindow))
            return;

        if (_modeKeyWindow is not null)
            _modeKeyWindow.PreviewKeyDown -= OnModeKey;

        _modeKeyWindow = window;
        _modeKeyWindow.PreviewKeyDown += OnModeKey;
    }

    private void OnModeKey(object sender, KeyEventArgs e)
    {
        if (e.Handled || e.IsRepeat || Keyboard.Modifiers != ModifierKeys.None)
            return;

        if (e.Key != Key.Enter || Keyboard.FocusedElement is TextBoxBase)
            return;

        if (CommitToolExtension())
        {
            e.Handled = true;
            return;
        }

        if (!FreehandFinishOpen() || Draft.Points.Count < 2)
            return;

        e.Handled = true;
        FinishLinearDraft();
    }

    private void OnModeClick(object sender, MouseButtonEventArgs e)
    {
        if (!e.Handled && e.ChangedButton == MouseButton.Left)
            RecordLinearClick(e);

        OnSelectClick(sender, e);
        OnSelectControlClick(sender, e);
        OnSelectShiftClick(sender, e);
        OnSelectWindowDown(sender, e);
        if (OnVertexDragDown(sender, e))
            EnterVertexDrag();
    }

    private void RecordLinearClick(MouseButtonEventArgs e)
    {
        var view = e.GetPosition(this);
        if (_calibrating || OnLegendOverlay(view))
            return;

        if (e.ClickCount >= 2 && CommitToolExtension())
        {
            e.Handled = true;
            return;
        }

        BindRecordDraft();
        if (_circleClosed || _arcPhase != 0 || ArmedToolId != LinearToolId || DraftKind == BoxKind)
            return;

        if (e.ClickCount >= 2)
        {
            DropDuplicateFinishPoint();
            e.Handled = true;
            if (Draft.Points.Count < 2)
            {
                NoteDraftMode();
                ApplyRecordPointer(view);
                return;
            }

            FinishLinearDraft();
            return;
        }

        var page = ToPage(view);
        GeometryRecordClick(page.X, page.Y);
        e.Handled = true;
        NoteDraftMode();
        ApplyRecordPointer(view);
    }

    private void OnModeUp(object sender, MouseButtonEventArgs e)
    {
        OnSelectClickUp(sender, e);
        OnSelectWindowUp(sender, e);
        OnVertexDragUp(sender, e);
    }

    private void OnModeLost(object sender, MouseEventArgs e)
    {
        OnSelectClickLost(sender, e);
        OnSelectWindowLost(sender, e);
        OnVertexDragLost(sender, e);
    }

    private void EnterVertexDrag()
    {
        _mode = SheetMode.VertexDrag;
    }

    private void LeaveVertexDrag()
    {
        if (_mode != SheetMode.VertexDrag)
            return;

        _mode = SheetMode.Idle;
        NoteDraftMode();
    }

    private void FinishLinearDraft()
    {
        if (!FreehandFinishOpen() || Draft.Points.Count < 2)
            return;

        FinishFreehandDraft();
    }

    private void OnModeMouseMove(object sender, MouseEventArgs e)
    {
        var view = e.GetPosition(this);
        TrackCrosshair(view);
        switch (_mode)
        {
            case SheetMode.Recording:
                ApplyRecordPointer(view);
                break;
            case SheetMode.Armed:
                ApplyRecordPointer(view);
                break;
            case SheetMode.VertexDrag:
                ApplyRecordPointer(view);
                if (!e.Handled)
                    OnVertexDragMove(sender, e);
                break;
            case SheetMode.SelectWindow:
                ApplyRecordPointer(view);
                break;
            default:
                ApplyRecordPointer(view);
                break;
        }

        MoveToolGhost(view);
    }

    private void NoteDraftMode()
    {
        if (_mode == SheetMode.VertexDrag || _mode == SheetMode.SelectWindow)
            return;

        if (Draft.Points.Count >= 2)
            _mode = SheetMode.Recording;
        else if (ArmedToolId.Length > 0)
            _mode = SheetMode.Armed;
        else
            _mode = SheetMode.Idle;
    }
}
