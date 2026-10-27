using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const string TestPageId = "test-page";
    private static readonly GeometryPoint TestVertex = new(160, 140);

    private readonly DispatcherTimer _guideSample = new() { Interval = TimeSpan.FromMilliseconds(50) };
    private TestPagePaint? _paint;
    private GeometryPoint? _pointer;

    public string PageId { get; private set; } = "";

    public Matrix ViewTransform { get; private set; } = Matrix.Identity;

    public bool IsPageOpen { get; private set; }

    public void MirrorArmedTool(string toolId)
    {
        ArmedToolId = toolId;
        Draft = new GeometryDraft();
        _paint?.InvalidateVisual();
    }

    public void InvalidateTestView()
    {
        _paint?.InvalidateVisual();
    }

    private void SheetView_Loaded(object sender, RoutedEventArgs e)
    {
        PageId = TestPageId;
        ViewTransform = Matrix.Identity;
        SheetCanvas.RenderTransform = new MatrixTransform(ViewTransform);
        IsPageOpen = true;

        // Stored vertex so a dwell can arm a guideline. No store and no page load.
        var section = new GeometrySection { PageId = TestPageId };
        section.Points.Add(TestVertex);
        section.Points.Add(new GeometryPoint(TestVertex.X + 160, TestVertex.Y));
        Sections = new List<GeometrySection> { section };

        _paint = new TestPagePaint(this);
        SheetCanvas.Children.Add(_paint);
        SheetCanvas.SizeChanged += (_, _) => FitPaint();
        FitPaint();

        SheetCanvas.MouseLeftButtonDown += SheetCanvas_MouseLeftButtonDown;
        SheetCanvas.MouseMove += SheetCanvas_MouseMove;
        _guideSample.Tick += GuideSample_Tick;
        _guideSample.Start();
        _paint?.InvalidateVisual();
    }

    private void SheetCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!IsPageOpen)
            return;

        var page = ToPage(e.GetPosition(SheetCanvas));
        if (ArmedToolId == LinearToolId)
            GeometryRecordClick(page.X, page.Y);
        else if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            GeometrySelectControlClick(page.X, page.Y);
        else if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            GeometrySelectShiftClick(page.X, page.Y);
        else
            GeometrySelectClick(page.X, page.Y);

        FollowPointer(page);
    }

    private void SheetCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (!IsPageOpen)
            return;

        FollowPointer(ToPage(e.GetPosition(SheetCanvas)));
    }

    private void GuideSample_Tick(object? sender, EventArgs e)
    {
        if (!IsPageOpen || !SheetCanvas.IsMouseOver || _pointer is not GeometryPoint page)
            return;

        FollowPointer(page);
    }

    private void FitPaint()
    {
        if (_paint == null)
            return;

        var width = Math.Max(SheetCanvas.ActualWidth, 0);
        var height = Math.Max(SheetCanvas.ActualHeight, 0);
        if (_paint.Width == width && _paint.Height == height)
            return;

        _paint.Width = width;
        _paint.Height = height;
        Canvas.SetLeft(_paint, 0);
        Canvas.SetTop(_paint, 0);
    }

    private void FollowPointer(GeometryPoint page)
    {
        if (!IsPageOpen)
            return;

        _pointer = page;
        GeometryGuide(page.X, page.Y, Environment.TickCount64);
        GeometryRecordMove(page.X, page.Y);
        _paint?.InvalidateVisual();
    }

    private GeometryPoint ToPage(Point viewPoint)
    {
        if (!ViewTransform.HasInverse)
            return new GeometryPoint(viewPoint.X, viewPoint.Y);

        var inverse = ViewTransform;
        inverse.Invert();
        var page = inverse.Transform(viewPoint);
        return new GeometryPoint(page.X, page.Y);
    }

    private sealed class TestPagePaint : FrameworkElement
    {
        private readonly SheetView _sheet;

        public TestPagePaint(SheetView sheet)
        {
            _sheet = sheet;
            IsHitTestVisible = false;
            HorizontalAlignment = HorizontalAlignment.Stretch;
            VerticalAlignment = VerticalAlignment.Stretch;
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            if (!_sheet.IsPageOpen)
                return;

            drawingContext.PushTransform(new MatrixTransform(_sheet.ViewTransform));
            _sheet.PaintSections(drawingContext);
            _sheet.PaintVertices(drawingContext);
            _sheet.PaintDraft(drawingContext);
            drawingContext.Pop();
        }
    }
}
