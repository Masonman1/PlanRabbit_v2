using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class FormBuilderView : UserControl
{
    private readonly List<FormRow> _rows = new();

    private bool _filling;

    private bool _sizing;

    private bool _dragging;

    private FormRow? _dragRow;

    private double _originX;

    private double _originY;

    private Point _grab;

    private bool _dragMoved;

    private double _size;

    private double _extentWidth;

    private double _extentHeight;

    private static ControlTemplate? _grip;

    public FormBuilderView()
    {
        InitializeComponent();
        Extent.Children.Add(ExtentGrip(true));
        Extent.Children.Add(ExtentGrip(false));
        FormFields.ApplyExtent(Extent);
    }

    public void Reload(IReadOnlyList<PropertyKey> keys)
    {
        var incoming = new Dictionary<string, PropertyKey>(StringComparer.Ordinal);
        foreach (var key in keys)
        {
            if (string.IsNullOrEmpty(key.Key))
                continue;

            incoming[key.Key] = key;
        }

        for (var index = _rows.Count - 1; index >= 0; index--)
        {
            if (!incoming.ContainsKey(_rows[index].Source.Key))
                _rows.RemoveAt(index);
        }

        for (var index = 0; index < _rows.Count; index++)
        {
            if (incoming.TryGetValue(_rows[index].Source.Key, out var fresh))
                _rows[index].Source = fresh;
        }

        foreach (var key in keys)
        {
            if (string.IsNullOrEmpty(key.Key))
                continue;

            if (_rows.Exists(row => string.Equals(row.Source.Key, key.Key, StringComparison.Ordinal)))
                continue;

            _rows.Add(new FormRow
            {
                Source = key,
                OnForm = Marked(key.Key)
            });
        }

        var selected = (PropertyList.SelectedItem as FormRow)?.Source.Key;
        ApplyLayout(selected);
    }

    private void ApplyLayout(string? selected)
    {
        if (Window.GetWindow(this) is MainWindow window)
        {
            foreach (var row in _rows)
            {
                if (string.IsNullOrEmpty(row.Source.Key))
                    continue;

                row.OnForm = window.ShowsOnForm(row.Source.Key);
            }

            var order = window.FormLayoutOrder();
            if (order.Count > 0)
                Arrange(order);
        }

        Bind(selected);
    }

    private void Arrange(IReadOnlyList<string> order)
    {
        var next = new List<FormRow>(_rows.Count);
        var used = new bool[_rows.Count];
        foreach (var name in order)
        {
            if (string.IsNullOrEmpty(name))
                continue;

            for (var index = 0; index < _rows.Count; index++)
            {
                if (used[index])
                    continue;

                if (!string.Equals(_rows[index].Source.Key, name, StringComparison.Ordinal))
                    continue;

                used[index] = true;
                next.Add(_rows[index]);
                break;
            }
        }

        for (var index = 0; index < _rows.Count; index++)
        {
            if (!used[index])
                next.Add(_rows[index]);
        }

        _rows.Clear();
        _rows.AddRange(next);
    }

    private void DragDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is Thumb || sender is not FrameworkElement source || source.Tag is not FormRow row)
            return;

        if (string.IsNullOrEmpty(row.Source.Key))
            return;

        _dragRow = row;
        _grab = e.GetPosition(Preview);
        FormFields.TryPosition(row.Source.Key, out _originX, out _originY);
        _dragMoved = false;
        _dragging = true;
        PropertyList.SelectedItem = row;
        source.CaptureMouse();
        e.Handled = true;
    }

    private void DragMove(object sender, MouseEventArgs e)
    {
        if (_dragRow is null || sender is not UIElement source || !source.IsMouseCaptured)
            return;

        if (string.IsNullOrEmpty(_dragRow.Source.Key))
            return;

        var point = e.GetPosition(Preview);
        var dx = point.X - _grab.X;
        var dy = point.Y - _grab.Y;
        if (!_dragMoved)
        {
            if (Math.Abs(dx) < FormFields.Step && Math.Abs(dy) < FormFields.Step)
                return;

            _dragMoved = true;
        }

        FormFields.SetPosition(_dragRow.Source.Key, _originX + dx, _originY + dy);
        MoveChrome(_dragRow);
        Preview.UpdateLayout();
        source.CaptureMouse();
        Remember();
    }

    private void DragUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is UIElement source)
            source.ReleaseMouseCapture();

        var key = _dragRow?.Source.Key;
        var moved = _dragMoved;
        _dragRow = null;
        _dragMoved = false;
        _dragging = false;
        if (moved)
            Bind(key);
    }

    private void WidthStarted(object sender, DragStartedEventArgs e)
    {
        if (sender is not Thumb thumb || thumb.Tag is not FieldChrome chrome)
            return;

        _sizing = true;
        _size = double.IsNaN(chrome.Editor.Width) ? chrome.Editor.ActualWidth : chrome.Editor.Width;
    }

    private void WidthDelta(object sender, DragDeltaEventArgs e)
    {
        if (sender is not Thumb thumb || thumb.Tag is not FieldChrome chrome)
            return;

        _size += e.HorizontalChange;
        FormFields.SetWidth(chrome.Row.Source.Key, _size);
        if (Window.GetWindow(this) is MainWindow widthWindow)
            widthWindow.HoldFormWidth(chrome.Row.Source.Key, _size);

        FormFields.ApplySize(chrome.Editor, chrome.Row.Source);
        Fit(chrome);
        Publish();
    }

    private void GapStarted(object sender, DragStartedEventArgs e)
    {
        if (sender is not Thumb thumb || thumb.Tag is not FieldChrome chrome)
            return;

        _sizing = true;
        _size = FormFields.CurrentGap(chrome.Label, chrome.Row.Source.Key);
        _grab = Mouse.GetPosition(this);
    }

    private void GapDelta(object sender, DragDeltaEventArgs e)
    {
        if (sender is not Thumb thumb || thumb.Tag is not FieldChrome chrome)
            return;

        var gap = _size + (Mouse.GetPosition(this).X - _grab.X);
        FormFields.SetGap(chrome.Row.Source.Key, gap);
        FormFields.ApplyPlace(chrome.Label, chrome.Host, chrome.Row.Source.Key);
        Publish();
    }

    private void LeadingStarted(object sender, DragStartedEventArgs e)
    {
        if (sender is not Thumb thumb || thumb.Tag is not FieldChrome chrome)
            return;

        _sizing = true;
        _size = FormFields.CurrentLeading(chrome.Row.Source.Key);
    }

    private void LeadingDelta(object sender, DragDeltaEventArgs e)
    {
        if (sender is not Thumb thumb || thumb.Tag is not FieldChrome chrome)
            return;

        _size += e.HorizontalChange;
        FormFields.SetLeading(chrome.Row.Source.Key, _size);
        FormFields.ApplyPlace(chrome.Label, chrome.Host, chrome.Row.Source.Key);
        Publish();
    }

    private void ExtentStarted(object sender, DragStartedEventArgs e)
    {
        _sizing = true;
        _extentWidth = FormFields.ExtentWidth();
        _extentHeight = FormFields.ExtentHeight();
    }

    private void ExtentWidthDelta(object sender, DragDeltaEventArgs e)
    {
        _extentWidth += e.HorizontalChange;
        CommitExtent();
    }

    private void ExtentHeightDelta(object sender, DragDeltaEventArgs e)
    {
        _extentHeight += e.VerticalChange;
        CommitExtent();
    }

    private void CommitExtent()
    {
        FormFields.SetExtent(_extentWidth, _extentHeight);
        FormFields.ApplyExtent(Extent);
    }

    private void HeightStarted(object sender, DragStartedEventArgs e)
    {
        if (sender is not Thumb thumb || thumb.Tag is not FieldChrome chrome)
            return;

        _sizing = true;
        _size = double.IsNaN(chrome.Editor.Height) ? chrome.Editor.ActualHeight : chrome.Editor.Height;
        _grab = Mouse.GetPosition(this);
    }

    private void HeightDelta(object sender, DragDeltaEventArgs e)
    {
        if (sender is not Thumb thumb || thumb.Tag is not FieldChrome chrome)
            return;

        var point = Mouse.GetPosition(this);
        var height = _size + (point.Y - _grab.Y);
        FormFields.SetHeight(chrome.Row.Source.Key, height);
        if (Window.GetWindow(this) is MainWindow heightWindow)
            heightWindow.HoldFormHeight(chrome.Row.Source.Key, height);

        FormFields.ApplySize(chrome.Editor, chrome.Row.Source);
        Fit(chrome);
        Publish();
    }

    private void SizeCompleted(object sender, DragCompletedEventArgs e)
    {
        _sizing = false;
        ShowPreview();
    }

    private void OnFormClick(object sender, RoutedEventArgs e)
    {
        if (_filling)
            return;

        if (sender is CheckBox box && box.DataContext is FormRow row)
        {
            row.OnForm = box.IsChecked == true;
            PropertyList.SelectedItem = row;
        }

        Publish();
    }

    private void Bind(string? selected)
    {
        _filling = true;
        PropertyList.ItemsSource = null;
        PropertyList.ItemsSource = _rows;
        if (!string.IsNullOrEmpty(selected))
        {
            for (var index = 0; index < _rows.Count; index++)
            {
                if (!string.Equals(_rows[index].Source.Key, selected, StringComparison.Ordinal))
                    continue;

                PropertyList.SelectedIndex = index;
                break;
            }
        }

        _filling = false;
        Publish();
    }

    private bool Marked(string key)
    {
        if (Window.GetWindow(this) is MainWindow window)
            return window.ShowsOnForm(key);

        return MainWindow.IsScaffoldKey(key);
    }

    private void Publish()
    {
        if (!_sizing && !_dragging)
            ShowPreview();

        Remember();
    }

    private void Remember()
    {
        if (_rows.Count == 0 || Window.GetWindow(this) is not MainWindow window)
            return;

        var order = new List<string>();
        var shown = new List<string>();
        foreach (var row in _rows)
        {
            if (string.IsNullOrEmpty(row.Source.Key))
                continue;

            order.Add(row.Source.Key);
            if (row.OnForm)
                shown.Add(row.Source.Key);
        }

        window.RememberFormLayout(order, shown);
    }

    private void ShowPreview()
    {
        Preview.Children.Clear();
        var slots = new List<FormFields.FieldSlot>();
        foreach (var item in _rows)
        {
            if (!item.OnForm || string.IsNullOrEmpty(item.Source.Key))
                continue;

            var caption = new TextBlock
            {
                Text = item.Label,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            var face = new Grid();
            face.Children.Add(caption);
            var label = new Border
            {
                Background = Brushes.Transparent,
                Child = face,
                Tag = item,
                Cursor = Cursors.SizeAll
            };
            label.MouseLeftButtonDown += DragDown;
            label.MouseMove += DragMove;
            label.MouseLeftButtonUp += DragUp;

            var editor = FormFields.Create(item.Source, "");
            editor.IsHitTestVisible = false;
            var host = new Grid
            {
                Background = Brushes.Transparent,
                Tag = item,
                Cursor = Cursors.SizeAll
            };
            host.MouseLeftButtonDown += DragDown;
            host.MouseMove += DragMove;
            host.MouseLeftButtonUp += DragUp;
            host.Children.Add(editor);

            var chrome = new FieldChrome(item, editor, host, label);
            face.Children.Add(GapGrip(chrome, HorizontalAlignment.Right));
            face.Children.Add(LeadingGrip(chrome));
            host.Children.Add(GapGrip(chrome, HorizontalAlignment.Left));
            host.Children.Add(WidthGrip(chrome));
            if (FormFields.IsMemo(item.Source))
                host.Children.Add(HeightGrip(chrome));

            Fit(chrome);
            slots.Add(new FormFields.FieldSlot(item.Source.Key, label, host));
        }

        FormFields.Place(Preview, slots);
        FormFields.ApplyExtent(Extent);
    }

    private static void Fit(FieldChrome chrome)
    {
        var editor = chrome.Editor;
        var host = chrome.Host;
        if (double.IsNaN(editor.Width))
        {
            host.ClearValue(WidthProperty);
            host.HorizontalAlignment = HorizontalAlignment.Stretch;
        }
        else
        {
            host.Width = editor.Width;
            host.HorizontalAlignment = HorizontalAlignment.Left;
        }

        if (double.IsNaN(editor.Height))
        {
            host.ClearValue(HeightProperty);
            host.VerticalAlignment = VerticalAlignment.Stretch;
        }
        else
        {
            host.Height = editor.Height;
            host.VerticalAlignment = VerticalAlignment.Top;
        }
    }

    private void MoveChrome(FormRow row)
    {
        FrameworkElement? label = null;
        FrameworkElement? editor = null;
        foreach (var child in Preview.Children)
        {
            if (child is not FrameworkElement element || !ReferenceEquals(element.Tag, row))
                continue;

            if (element is Border)
                label = element;
            else
                editor = element;
        }

        if (label is null || editor is null)
            return;

        FormFields.ApplyPlace(label, editor, row.Source.Key);
    }

    private Thumb ExtentGrip(bool width)
    {
        var thumb = Grip(width ? Cursors.SizeWE : Cursors.SizeNS);
        thumb.HorizontalAlignment = HorizontalAlignment.Right;
        thumb.VerticalAlignment = VerticalAlignment.Bottom;
        thumb.Margin = width
            ? new Thickness(0, 0, 0, FormFields.Step)
            : new Thickness(0, 0, FormFields.Step, 0);
        thumb.DragStarted += ExtentStarted;
        if (width)
            thumb.DragDelta += ExtentWidthDelta;
        else
            thumb.DragDelta += ExtentHeightDelta;

        thumb.DragCompleted += SizeCompleted;
        return thumb;
    }

    private Thumb GapGrip(FieldChrome chrome, HorizontalAlignment edge)
    {
        var thumb = Grip(Cursors.SizeWE);
        thumb.HorizontalAlignment = edge;
        thumb.VerticalAlignment = VerticalAlignment.Center;
        thumb.Tag = chrome;
        thumb.DragStarted += GapStarted;
        thumb.DragDelta += GapDelta;
        thumb.DragCompleted += SizeCompleted;
        return thumb;
    }

    private Thumb LeadingGrip(FieldChrome chrome)
    {
        var thumb = Grip(Cursors.SizeWE);
        thumb.HorizontalAlignment = HorizontalAlignment.Left;
        thumb.VerticalAlignment = VerticalAlignment.Center;
        thumb.Tag = chrome;
        thumb.DragStarted += LeadingStarted;
        thumb.DragDelta += LeadingDelta;
        thumb.DragCompleted += SizeCompleted;
        return thumb;
    }

    private Thumb WidthGrip(FieldChrome chrome)
    {
        var thumb = Grip(Cursors.SizeWE);
        thumb.HorizontalAlignment = HorizontalAlignment.Right;
        thumb.VerticalAlignment = VerticalAlignment.Center;
        thumb.Tag = chrome;
        thumb.DragStarted += WidthStarted;
        thumb.DragDelta += WidthDelta;
        thumb.DragCompleted += SizeCompleted;
        return thumb;
    }

    private Thumb HeightGrip(FieldChrome chrome)
    {
        var thumb = Grip(Cursors.SizeNS);
        thumb.HorizontalAlignment = HorizontalAlignment.Center;
        thumb.VerticalAlignment = VerticalAlignment.Bottom;
        thumb.Tag = chrome;
        thumb.DragStarted += HeightStarted;
        thumb.DragDelta += HeightDelta;
        thumb.DragCompleted += SizeCompleted;
        return thumb;
    }

    private static Thumb Grip(Cursor cursor)
    {
        return new Thumb
        {
            Width = FormFields.Step,
            Height = FormFields.Step,
            Cursor = cursor,
            Template = GripTemplate()
        };
    }

    private static ControlTemplate GripTemplate()
    {
        if (_grip is not null)
            return _grip;

        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, Brushes.DimGray);
        border.SetValue(Border.BorderBrushProperty, Brushes.Black);
        border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        _grip = new ControlTemplate(typeof(Thumb)) { VisualTree = border };
        return _grip;
    }

    private sealed class FieldChrome
    {
        internal FieldChrome(FormRow row, Control editor, Grid host, FrameworkElement label)
        {
            Row = row;
            Editor = editor;
            Host = host;
            Label = label;
        }

        internal FormRow Row { get; }

        internal Control Editor { get; }

        internal Grid Host { get; }

        internal FrameworkElement Label { get; }
    }

    public sealed class FormRow
    {
        public PropertyKey Source { get; set; } = new();

        public string Label
        {
            get
            {
                if (string.IsNullOrEmpty(Source.Label))
                    return Source.Key;

                return Source.Label;
            }
        }

        public bool OnForm { get; set; }
    }
}
