using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private Window? _finishKeyWindow;

    public void GeometryFinishClick(GeometryInstance instance, string pageId, double? pageScale)
    {
        Stop();
    }

    private void AttachFinishInput()
    {
        PreviewMouseLeftButtonDown += OnFinishMouse;
        Loaded += OnFinishLoaded;
        if (IsLoaded)
            OnFinishLoaded(this, new RoutedEventArgs());
    }

    private void OnFinishLoaded(object sender, RoutedEventArgs e)
    {
        var window = Window.GetWindow(this);
        if (window is null || ReferenceEquals(window, _finishKeyWindow))
            return;

        if (_finishKeyWindow is not null)
            _finishKeyWindow.PreviewKeyDown -= OnFinishKey;

        _finishKeyWindow = window;
        _finishKeyWindow.PreviewKeyDown += OnFinishKey;
    }

    private void OnFinishKey(object sender, KeyEventArgs e)
    {
        if (e.Handled || e.IsRepeat || Keyboard.Modifiers != ModifierKeys.None)
            return;

        if (e.Key != Key.Enter || Keyboard.FocusedElement is TextBoxBase)
            return;

        if (!FreehandFinishOpen() || Draft.Points.Count < 2)
            return;

        e.Handled = true;
        FinishFreehandDraft();
    }

    private void OnFinishMouse(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || e.ChangedButton != MouseButton.Left || e.ClickCount < 2)
            return;

        if (_calibrating || OnLegendOverlay(e.GetPosition(this)))
            return;

        if (!FreehandFinishOpen())
            return;

        // The first half of this double-click already stored a point.
        // That point is dropped only when it sits inside the click slop of the point before it.
        if (Draft.Points.Count >= 2 && !DraftPointEndsArc(Draft.Points.Count - 1))
        {
            var before = Draft.Points[Draft.Points.Count - 2];
            var last = Draft.Points[Draft.Points.Count - 1];
            if (DragViewPixels(before.X, before.Y, last.X, last.Y) <= VertexDragSlop)
                Draft.Points.RemoveAt(Draft.Points.Count - 1);
        }

        if (Draft.Points.Count < 2)
            return;

        e.Handled = true;
        FinishFreehandDraft();
    }

    private bool FreehandFinishOpen()
    {
        BindRecordDraft();
        if (_calibrating || _arcPhase != 0)
            return false;

        return ArmedToolId == LinearToolId && DraftKind != BoxKind;
    }

    private void AddBoxCorners(GeometrySection section)
    {
        WriteBox(section, Draft.Points[0], Draft.Points[1]);
    }

    private void AddArcEdgeFlags(GeometrySection section)
    {
        var edges = section.Points.Count - 1;
        if (edges < 1 || _arcEnds.Count == 0)
            return;

        var flags = new bool[edges];
        var curved = false;
        foreach (var end in _arcEnds)
        {
            if (end < 2 || end >= section.Points.Count)
                continue;

            flags[end - 2] = true;
            flags[end - 1] = true;
            curved = true;
        }

        if (!curved)
            return;

        for (var i = 0; i < edges; i++)
            section.EdgeFlags.Add(flags[i]);
    }

    public void FinishFreehandDraft()
    {
        Stop();
    }

    private GeometryInstance? FinishInstance()
    {
        var host = Window.GetWindow(this) as MainWindow;
        if (host?.NextFinish is GeometryInstance armed && !string.IsNullOrEmpty(armed.Id))
            return armed;

        return null;
    }
}
