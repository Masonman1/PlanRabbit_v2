using System.Windows;
using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private Window? _typedKeyWindow;

    // Distance is feet on the page scale. Angle is degrees from +X in page space.
    public bool GeometryRecordTyped(string instanceId, string pageId, double distance, double angleDegrees)
    {
        if (_circleClosed || DraftPoints.Count < 1)
            return false;

        if (string.IsNullOrEmpty(instanceId) || string.IsNullOrEmpty(pageId))
            return false;

        if (!string.Equals(instanceId, RecordInstanceId, StringComparison.Ordinal)
            || !string.Equals(pageId, CurrentDraft().PageId, StringComparison.Ordinal))
            return false;

        if (!double.IsFinite(distance) || !double.IsFinite(angleDegrees))
            return false;

        var rate = FeetPerPaperInch(pageId);
        if (!double.IsFinite(rate) || rate <= 0)
            return false;

        var pixels = distance / rate * PagePixelsPerPaperInch;
        if (!double.IsFinite(pixels))
            return false;

        var last = DraftPoints[^1];
        var radians = angleDegrees * Math.PI / 180d;
        AppendDraftPoint(SnapWinner(
            last.X + (pixels * Math.Cos(radians)),
            last.Y + (pixels * Math.Sin(radians))));
        InvalidateOverlay();
        return true;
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
        if (e.Handled || !IsActiveSheet() || e.IsRepeat || Keyboard.Modifiers != ModifierKeys.None)
            return;

        if (e.Key != Key.Left && e.Key != Key.Up && e.Key != Key.Right && e.Key != Key.Down)
            return;

        if (!LinearToolOn())
            return;

        if (OpenAddLine() == GeometryOutcome.ExtendDraft)
            e.Handled = true;
    }
}
