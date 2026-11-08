using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace Workbench.Editor;

public partial class SheetView
{
    private Window? _recordMoveWindow;

    public void GeometryRecordMove(double x, double y)
    {
        GeometryGuide(x, y, Environment.TickCount64);
        BindRecordDraft();
        if (_circleClosed || DraftKind == BoxKind || ArmedToolId != LinearToolId || Draft.Points.Count < 1)
        {
            Draft.RubberBandEnd = null;
            return;
        }

        Draft.RubberBandEnd = SnapWinner(x, y);
    }

    private void AttachRecordMove()
    {
        AddHandler(PreviewMouseMoveEvent, new MouseEventHandler(OnRecordPointerMove), true);
        AddHandler(PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(OnRecordPointerDown), true);
        Loaded += OnRecordMoveLoaded;
        if (IsLoaded)
            OnRecordMoveLoaded(this, new RoutedEventArgs());
    }

    private void OnRecordMoveLoaded(object sender, RoutedEventArgs e)
    {
        var window = Window.GetWindow(this);
        if (window is null || ReferenceEquals(window, _recordMoveWindow))
            return;

        if (_recordMoveWindow is not null)
            _recordMoveWindow.PreviewKeyDown -= OnRecordMoveKey;

        _recordMoveWindow = window;
        _recordMoveWindow.PreviewKeyDown += OnRecordMoveKey;
    }

    private void OnRecordPointerMove(object sender, MouseEventArgs e)
    {
        ApplyRecordPointer(e.GetPosition(this));
    }

    private void OnRecordPointerDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        var view = e.GetPosition(this);
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => ApplyRecordPointer(view)));
    }

    private void OnRecordMoveKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
            return;

        var view = Mouse.GetPosition(this);
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => ApplyRecordPointer(view)));
    }

    private void ApplyRecordPointer(Point view)
    {
        var page = ViewToPage(view);
        GeometryRecordMove(page.X, page.Y);
        _pageStroke?.InvalidateVisual();
    }
}
