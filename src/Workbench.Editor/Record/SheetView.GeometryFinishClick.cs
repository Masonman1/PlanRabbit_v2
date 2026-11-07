using System.Data.Common;
using System.IO;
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
        if (Draft.Points.Count < 2)
            return;

        var section = new GeometrySection
        {
            PageId = pageId
        };
        foreach (var point in Draft.Points)
            section.Points.Add(point);

        var kept = false;
        var store = JobGeometryStore();
        if (store is not null)
        {
            try
            {
                store.WriteSection(instance, section, pageScale);
                kept = LoadStoredPage(pageId);
            }
            catch (Exception error) when (error is InvalidOperationException
                or IOException
                or ArgumentException
                or DbException)
            {
                kept = false;
            }
        }

        if (!kept)
        {
            var listed = new List<GeometrySection>(Sections.Count + 1);
            foreach (var item in Sections)
                listed.Add(item);

            listed.Add(section);
            Sections = listed;
        }

        Draft.Points.Clear();
        Draft.RubberBandEnd = null;
        _pageStroke?.InvalidateVisual();
        if (Window.GetWindow(this) is MainWindow host)
            host.RefreshInstanceLists();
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
        if (Draft.Points.Count >= 3)
            Draft.Points.RemoveAt(Draft.Points.Count - 1);

        if (Draft.Points.Count < 2)
            return;

        e.Handled = true;
        FinishFreehandDraft();
    }

    private bool FreehandFinishOpen()
    {
        BindRecordDraft();
        if (_calibrating || _circleClosed || _arcPhase != 0 || _arcEnds.Count > 0)
            return false;

        return ArmedToolId == LinearToolId && DraftKind != BoxKind;
    }

    private void FinishFreehandDraft()
    {
        var pageId = ScalePageId();
        var rate = string.IsNullOrEmpty(pageId) ? 0 : FeetPerPaperInch(pageId);
        GeometryFinishClick(FinishInstance(), pageId, rate == 0 ? null : rate);
    }

    private GeometryInstance FinishInstance()
    {
        var host = Window.GetWindow(this) as MainWindow;
        if (host?.NextFinish is GeometryInstance armed && !string.IsNullOrEmpty(armed.Id))
            return armed;

        var toolId = host is not null && !string.IsNullOrEmpty(host.ArmedToolId)
            ? host.ArmedToolId
            : ToolTemplate.LinearDefaultId;

        return new GeometryInstance
        {
            Id = Guid.NewGuid().ToString("D"),
            ToolId = toolId
        };
    }
}
