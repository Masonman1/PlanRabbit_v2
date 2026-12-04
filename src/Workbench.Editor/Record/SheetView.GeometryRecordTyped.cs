using System.Windows;
using System.Windows.Input;

namespace Workbench.Editor;

public partial class SheetView
{
    private Window? _typedKeyWindow;

    // Distance is feet on the page scale. Angle is degrees from +X in page space.
    public bool GeometryRecordTyped(string instanceId, string pageId, double distance, double angleDegrees)
    {
        BindRecordDraft();
        if (_circleClosed || ArmedToolId != LinearToolId || Draft.Points.Count < 1)
            return false;

        if (string.IsNullOrEmpty(instanceId) || string.IsNullOrEmpty(pageId))
            return false;

        if (!string.Equals(instanceId, _recordInstanceId, StringComparison.Ordinal)
            || !string.Equals(pageId, _recordPageId, StringComparison.Ordinal))
            return false;

        if (!double.IsFinite(distance) || !double.IsFinite(angleDegrees))
            return false;

        var rate = FeetPerPaperInch(pageId);
        if (!double.IsFinite(rate) || rate <= 0)
            return false;

        var pixels = distance / rate * PagePixelsPerPaperInch;
        if (!double.IsFinite(pixels))
            return false;

        var last = Draft.Points[^1];
        var radians = angleDegrees * Math.PI / 180d;
        Draft.Append(SnapWinner(
            last.X + (pixels * Math.Cos(radians)),
            last.Y + (pixels * Math.Sin(radians))));
        InvalidateOverlay();
        return true;
    }

    public void OpenAddLine()
    {
        if (ArmedToolId != LinearToolId)
            return;

        if (!AddLineDialog.TryShow(Window.GetWindow(this), out var distance, out var angle))
            return;

        GeometryRecordTyped(_recordInstanceId, _recordPageId, distance, angle);
    }

    private void AttachTypedInput()
    {
        Loaded += OnTypedLoaded;
        if (IsLoaded)
            OnTypedLoaded(this, new RoutedEventArgs());
    }

    private void OnTypedLoaded(object sender, RoutedEventArgs e)
    {
        var window = Window.GetWindow(this);
        if (window is null || ReferenceEquals(window, _typedKeyWindow))
            return;

        if (_typedKeyWindow is not null)
            _typedKeyWindow.PreviewKeyDown -= OnTypedKey;

        _typedKeyWindow = window;
        _typedKeyWindow.PreviewKeyDown += OnTypedKey;
    }

    private void OnTypedKey(object sender, KeyEventArgs e)
    {
        if (e.Handled || e.IsRepeat || Keyboard.Modifiers != ModifierKeys.None)
            return;

        if (e.Key != Key.Left && e.Key != Key.Up && e.Key != Key.Right && e.Key != Key.Down)
            return;

        if (ArmedToolId != LinearToolId)
            return;

        e.Handled = true;
        OpenAddLine();
    }
}
