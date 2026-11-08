using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Workbench.Domain;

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

        GeometryPoint end;
        if (!VertexSnap)
            end = new GeometryPoint(x, y);
        else if (TrySnapVertex(x, y, out var vertex))
            end = vertex;
        else if (SnapCrossing(x, y) is GeometryPoint crossing)
            end = crossing;
        else if (SnapEdge(x, y) is GeometryPoint edgeMeeting)
            end = edgeMeeting;
        else if (TryBandGuideline(x, y, out var bandMeeting))
            end = bandMeeting;
        else
        {
            var ortho = Ortho(x, y);
            if (ortho.X != x || ortho.Y != y)
                end = ortho;
            else
                end = GeometryGuideLock(x, y);
        }

        Draft.RubberBandEnd = end;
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
