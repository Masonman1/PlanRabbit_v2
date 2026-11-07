using System.Windows;
using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const int ArcThroughPhase = 1;

    private const int ArcEndPhase = 2;

    private GeometryDraft? _recordDraft;

    private int _arcPhase;

    private int _arcStartIndex = -1;

    private readonly HashSet<int> _arcEnds = new();

    private Window? _arcKeyWindow;

    public bool GeometryRecordArcKey()
    {
        BindRecordDraft();
        if (_circleClosed || _arcPhase != 0)
            return false;

        if (ArmedToolId != LinearToolId || DraftKind == BoxKind || Draft.Points.Count < 1)
            return false;

        _arcStartIndex = Draft.Points.Count - 1;
        _arcPhase = ArcThroughPhase;
        return true;
    }

    public void GeometryRecordArc(double x, double y)
    {
        BindRecordDraft();
        if (_circleClosed || _arcPhase == 0 || ArmedToolId != LinearToolId)
            return;

        if (!double.IsFinite(x) || !double.IsFinite(y))
            return;

        var point = ArcPoint(x, y);
        if (_arcPhase == ArcThroughPhase)
        {
            Draft.Points.Add(point);
            _arcPhase = ArcEndPhase;
            return;
        }

        if (GeometryRecordCircle(x, y) || GeometryRecordCircle(point.X, point.Y))
            return;

        Draft.Points.Add(point);
        RememberArcEnd(Draft.Points.Count - 1);
        _arcPhase = 0;
    }

    private void AttachArcInput()
    {
        PreviewMouseLeftButtonDown += OnArcMouse;
        Loaded += OnArcLoaded;
        if (IsLoaded)
            OnArcLoaded(this, new RoutedEventArgs());
    }

    private void OnArcLoaded(object sender, RoutedEventArgs e)
    {
        var window = Window.GetWindow(this);
        if (window is null || ReferenceEquals(window, _arcKeyWindow))
            return;

        if (_arcKeyWindow is not null)
            _arcKeyWindow.PreviewKeyDown -= OnArcKey;

        _arcKeyWindow = window;
        _arcKeyWindow.PreviewKeyDown += OnArcKey;
    }

    private void OnArcKey(object sender, KeyEventArgs e)
    {
        if (e.Handled || e.Key != Key.A || Keyboard.Modifiers != ModifierKeys.None)
            return;

        if (!GeometryRecordArcKey())
            return;

        e.Handled = true;
    }

    private void OnArcMouse(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || e.ChangedButton != MouseButton.Left)
            return;

        BindRecordDraft();
        if (_circleClosed || _arcPhase == 0)
            return;

        var page = ViewToPage(e.GetPosition(this));
        GeometryRecordArc(page.X, page.Y);
        e.Handled = true;
        _pageStroke?.InvalidateVisual();
    }

    private GeometryPoint ArcPoint(double x, double y)
    {
        if (TrySnapVertex(x, y, out var vertex))
            return vertex;

        if (SnapCrossing(x, y) is GeometryPoint crossing)
            return crossing;

        return GeometryGuideLock(x, y);
    }

    private void BindRecordDraft()
    {
        if (ReferenceEquals(_recordDraft, Draft))
            return;

        _recordDraft = Draft;
        _arcPhase = 0;
        _arcStartIndex = -1;
        _arcEnds.Clear();
        _circleClosed = false;
    }

    private void RememberArcEnd(int index)
    {
        _arcEnds.Add(index);
    }

    private bool DraftPointEndsArc(int index)
    {
        return _arcEnds.Contains(index);
    }
}
