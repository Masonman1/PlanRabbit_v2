using System.Windows;
using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const int ArcThroughPhase = 1;

    private const int ArcEndPhase = 2;

    private int _arcPhase;

    private int _arcStartIndex = -1;

    private readonly HashSet<int> _arcEnds = new();

    private Window? _arcKeyWindow;

    public void GeometryRecordArc(double x, double y)
    {
        if (_circleClosed || _arcPhase == 0)
            return;

        if (!double.IsFinite(x) || !double.IsFinite(y))
            return;

        var point = ArcPoint(x, y);
        if (_arcPhase == ArcThroughPhase)
        {
            AppendDraftPoint(point);
            _arcPhase = ArcEndPhase;
            return;
        }

        AppendDraftPoint(point);
        RememberArcEnd(DraftPoints.Count - 1);
        _arcPhase = 0;
    }

    private void StartArc()
    {
        if (_circleClosed || _arcPhase != 0)
            return;

        if (DraftKind == BoxKind || DraftPoints.Count < 1)
            return;

        _arcStartIndex = DraftPoints.Count - 1;
        _arcPhase = ArcThroughPhase;
    }

    private void ResetArcScratch()
    {
        _arcPhase = 0;
        _arcStartIndex = -1;
        _arcEnds.Clear();
        _circleClosed = false;
    }

    private void AttachArcInput()
    {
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
        if (e.Handled || !IsActiveSheet() || e.Key != Key.A || Keyboard.Modifiers != ModifierKeys.None)
            return;

        if (!LinearToolOn())
            return;

        _gestureSource = GestureSource.ArcKey;
        var outcome = Dispatch(GeometryGestureKind.Extend, ReadFacts());
        if (outcome == GeometryOutcome.ExtendDraft)
            e.Handled = true;
    }

    private GeometryPoint ArcPoint(double x, double y)
    {
        return SnapWinner(x, y);
    }

    private void RememberArcEnd(int index)
    {
        _arcEnds.Add(index);
    }

    private bool DraftPointEndsArc(int index)
    {
        return _arcEnds.Contains(index);
    }

    private bool DraftGuideThrough(int index)
    {
        var points = DraftPoints;
        if (index < 0 || index >= points.Count)
            return false;

        if (_arcPhase == ArcEndPhase && index == points.Count - 1)
            return true;

        return index + 1 < points.Count && DraftPointEndsArc(index + 1);
    }
}
