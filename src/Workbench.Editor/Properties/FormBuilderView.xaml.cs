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

    private FrameworkElement? _dragElement;

    private string? _dragKey;

    private double _originX;

    private double _originY;

    private Point _grab;

    private bool _dragMoved;

    private double _extentWidth;

    private double _extentHeight;

    public FormBuilderView()
    {
        InitializeComponent();
        FormFields.ApplyPadding(Preview);
        FormFields.ApplyPadding(Guide);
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
        if (e.OriginalSource is Thumb || sender is not FrameworkElement source)
            return;

        var key = PositionKey(source.Tag);
        if (string.IsNullOrEmpty(key))
            return;

        _dragElement = source;
        _dragKey = key;
        _grab = e.GetPosition(Preview);
        FormFields.TryPosition(key, out _originX, out _originY);
        _dragMoved = false;
        _dragging = true;
        if (source.Tag is FormRow row)
            PropertyList.SelectedItem = row;

        source.CaptureMouse();
        e.Handled = true;
    }

    private static string PositionKey(object? tag)
    {
        if (tag is FormRow row)
            return row.Source.Key;

        if (tag is string key)
            return key;

        return "";
    }

    private void DragMove(object sender, MouseEventArgs e)
    {
        if (_dragElement is null || sender is not FrameworkElement source || !source.IsMouseCaptured)
            return;

        if (string.IsNullOrEmpty(_dragKey))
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

        FormFields.SetPosition(_dragKey, _originX + dx, _originY + dy);
        if (source.Tag is FormRow row)
            MoveChrome(row);
        else
            FormFields.ApplyButton(source, _dragKey);

        Preview.UpdateLayout();
        source.CaptureMouse();
        Remember();
    }

    private void DragUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is UIElement source)
            source.ReleaseMouseCapture();

        var key = _dragKey;
        var moved = _dragMoved;
        var field = _dragElement?.Tag is FormRow;
        _dragElement = null;
        _dragKey = null;
        _dragMoved = false;
        _dragging = false;
        if (moved && field)
            Bind(key);
    }

    internal void BeginChrome()
    {
        _sizing = true;
    }

    internal void EndChrome()
    {
        _sizing = false;
    }

    internal void KeepLayout()
    {
        Remember();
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
            var label = new Border
            {
                Background = Brushes.Transparent,
                Child = caption,
                Tag = item,
                Cursor = Cursors.SizeAll
            };
            label.MouseLeftButtonDown += DragDown;
            label.MouseMove += DragMove;
            label.MouseLeftButtonUp += DragUp;

            var editor = FormFields.Create(item.Source, "");
            editor.IsHitTestVisible = false;
            editor.ClearValue(WidthProperty);
            editor.ClearValue(HeightProperty);
            editor.ClearValue(MinHeightProperty);
            editor.HorizontalAlignment = HorizontalAlignment.Stretch;
            editor.VerticalAlignment = VerticalAlignment.Stretch;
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
            slots.Add(new FormFields.FieldSlot(item.Source.Key, label, host));
        }

        FormFields.Place(Preview, slots);
        FormFields.PlaceButtons(Preview, new List<FormFields.ButtonSlot>
        {
            BuilderButton(FormFields.AdvancedButton, "Advanced"),
            BuilderButton(FormFields.OkButton, "OK"),
            BuilderButton(FormFields.CancelButton, "Cancel")
        });
        FormFields.ApplyExtent(Extent);
    }

    private FormFields.ButtonSlot BuilderButton(string key, string caption)
    {
        var face = new Button
        {
            Content = caption,
            Focusable = false,
            IsTabStop = false,
            IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Top
        };
        var host = new Border
        {
            Background = Brushes.Transparent,
            Cursor = Cursors.SizeAll,
            Tag = key,
            Child = face
        };
        host.MouseLeftButtonDown += DragDown;
        host.MouseMove += DragMove;
        host.MouseLeftButtonUp += DragUp;
        return new FormFields.ButtonSlot(key, host);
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
        var thumb = FormFields.Handle(width ? Cursors.SizeWE : Cursors.SizeNS);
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
