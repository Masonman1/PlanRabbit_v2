using System.Windows;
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
    }

    private void OnModeMouseMove(object sender, MouseEventArgs e)
    {
        switch (_mode)
        {
            case SheetMode.Recording:
                ApplyRecordPointer(e.GetPosition(this));
                break;
            case SheetMode.Armed:
                ApplyRecordPointer(e.GetPosition(this));
                break;
            case SheetMode.VertexDrag:
                ApplyRecordPointer(e.GetPosition(this));
                if (!e.Handled)
                    OnVertexDragMove(sender, e);
                break;
            case SheetMode.SelectWindow:
                ApplyRecordPointer(e.GetPosition(this));
                break;
            default:
                ApplyRecordPointer(e.GetPosition(this));
                break;
        }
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
