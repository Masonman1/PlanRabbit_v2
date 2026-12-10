using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Workbench.Data;

namespace Workbench.Editor;

public partial class FormBuilderView : UserControl
{
    private readonly List<Field> _fields = new();

    private FormSheet? _sheet;

    private bool _sizing;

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
    }

    internal readonly struct BuilderKey
    {
        internal BuilderKey(string key, PropertyTarget target)
        {
            Key = key ?? "";
            Target = target ?? throw new ArgumentNullException(nameof(target));
        }

        internal string Key { get; }

        internal PropertyTarget Target { get; }
    }

    internal void Show(FormSheet sheet, IList<AdvancedTree.AdvancedRow> rows, IReadOnlyList<BuilderKey> keys)
    {
        _sheet = sheet;
        Load(rows, keys);
        var selected = (PropertyList.SelectedItem as AdvancedTree.AdvancedRow)?.Name;
        Bind(selected);
    }

    internal void WriteLayout()
    {
        var store = new PropertyStore();
        foreach (var field in _fields)
        {
            var value = PropertyRowValue.From(field.Stored, field.Row);
            var written = field.Target.Level switch
            {
                PropertyLevel.Template => store.WriteTemplate(field.Target, field.Key, value),
                PropertyLevel.Definition => store.WriteDefinition(field.Target, field.Key, value),
                _ => 0
            };
            if (written != 1)
                throw new InvalidOperationException("The value was not saved.");
        }
    }

    private void Load(IList<AdvancedTree.AdvancedRow> rows, IReadOnlyList<BuilderKey> keys)
    {
        _fields.Clear();
        if (rows is null || keys is null)
            return;

        var store = new PropertyStore();
        foreach (var call in keys)
        {
            if (call.Key.Length == 0)
                continue;

            var row = Find(rows, call);
            if (row is null)
                continue;

            try
            {
                var stored = store.Read(call.Target, call.Key);
                if (stored is null)
                    continue;

                if (!LayoutDiffers(row, stored))
                    ApplyLayout(row, stored);

                _fields.Add(new Field(call.Key, call.Target, stored, row));
            }
            catch (Exception error) when (Fault(error))
            {
            }
        }
    }

    private static AdvancedTree.AdvancedRow? Find(IList<AdvancedTree.AdvancedRow> rows, BuilderKey call)
    {
        foreach (var row in rows)
        {
            if (!string.Equals(row.Name, call.Key, StringComparison.Ordinal))
                continue;

            if (call.Target.Level == PropertyLevel.Definition
                && !string.Equals(row.Group ?? "", call.Target.Id, StringComparison.Ordinal))
                continue;

            return row;
        }

        return null;
    }

    private static void ApplyLayout(AdvancedTree.AdvancedRow row, PropertyValue stored)
    {
        row.OnForm = stored.OnForm != 0;
        row.FormOrder = stored.FormOrder;
        row.FormWidth = stored.FormWidth ?? "";
        row.FormHeight = stored.FormHeight ?? "";
        row.FormX = stored.FormX ?? "";
        row.FormY = stored.FormY ?? "";
        row.FormLabelGap = stored.FormLabelGap ?? "";
        row.FormLeadingGap = stored.FormLeadingGap ?? "";
    }

    private static bool LayoutDiffers(AdvancedTree.AdvancedRow row, PropertyValue stored)
    {
        return row.OnForm != (stored.OnForm != 0)
            || row.FormOrder != stored.FormOrder
            || !string.Equals(row.FormWidth ?? "", stored.FormWidth ?? "", StringComparison.Ordinal)
            || !string.Equals(row.FormHeight ?? "", stored.FormHeight ?? "", StringComparison.Ordinal)
            || !string.Equals(row.FormX ?? "", stored.FormX ?? "", StringComparison.Ordinal)
            || !string.Equals(row.FormY ?? "", stored.FormY ?? "", StringComparison.Ordinal)
            || !string.Equals(row.FormLabelGap ?? "", stored.FormLabelGap ?? "", StringComparison.Ordinal)
            || !string.Equals(row.FormLeadingGap ?? "", stored.FormLeadingGap ?? "", StringComparison.Ordinal);
    }

    private static bool Fault(Exception error)
    {
        return error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException;
    }

    private void DragDown(object sender, MouseButtonEventArgs e)
    {
        if (_sheet is null || e.OriginalSource is Thumb || sender is not FrameworkElement source)
            return;

        var key = PositionKey(source.Tag);
        if (string.IsNullOrEmpty(key))
            return;

        _dragElement = source;
        _dragKey = key;
        _grab = e.GetPosition(Preview);
        _sheet.TryPosition(key, out _originX, out _originY);
        _dragMoved = false;
        if (source.Tag is AdvancedTree.AdvancedRow row)
            PropertyList.SelectedItem = row;

        source.CaptureMouse();
        e.Handled = true;
    }

    private static string PositionKey(object? tag)
    {
        if (tag is AdvancedTree.AdvancedRow row)
            return row.Name ?? "";

        if (tag is string key)
            return key;

        return "";
    }

    private void DragMove(object sender, MouseEventArgs e)
    {
        if (_sheet is null || _dragElement is null || sender is not FrameworkElement source || !source.IsMouseCaptured)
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

        _sheet.SetPosition(_dragKey, _originX + dx, _originY + dy);
        if (source.Tag is AdvancedTree.AdvancedRow row)
            MoveChrome(row);

        Preview.UpdateLayout();
        source.CaptureMouse();
    }

    private void DragUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is UIElement source)
            source.ReleaseMouseCapture();

        var key = _dragKey;
        var moved = _dragMoved;
        var field = _dragElement?.Tag is AdvancedTree.AdvancedRow;
        _dragElement = null;
        _dragKey = null;
        _dragMoved = false;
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
    }

    private void ExtentStarted(object sender, DragStartedEventArgs e)
    {
        if (_sheet is null)
            return;

        _sizing = true;
        _extentWidth = _sheet.ExtentWidth();
        _extentHeight = _sheet.ExtentHeight();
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
        if (_sheet is null)
            return;

        _sheet.SetExtent(_extentWidth, _extentHeight);
        FormFields.ApplyExtent(Extent, _sheet);
    }

    private void SizeCompleted(object sender, DragCompletedEventArgs e)
    {
        _sizing = false;
        ShowPreview();
    }

    private void Bind(string? selected)
    {
        if (_sheet is null)
            return;

        var rows = _sheet.Checked();
        PropertyList.ItemsSource = null;
        PropertyList.ItemsSource = rows;
        if (!string.IsNullOrEmpty(selected))
        {
            for (var index = 0; index < rows.Count; index++)
            {
                if (!string.Equals(rows[index].Name, selected, StringComparison.Ordinal))
                    continue;

                PropertyList.SelectedIndex = index;
                break;
            }
        }

        if (!_sizing)
            ShowPreview();
    }

    private void ShowPreview()
    {
        if (_sheet is null)
            return;

        Preview.Children.Clear();
        var slots = new List<FormFields.FieldSlot>();
        foreach (var item in _sheet.Checked())
        {
            if (string.IsNullOrEmpty(item.Name))
                continue;

            var caption = new TextBlock
            {
                Text = item.Name,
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

            var editor = FormFields.Create(item.Type, item.Name, "");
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
            slots.Add(new FormFields.FieldSlot(item.Name, label, host));
        }

        FormFields.Place(Preview, slots, _sheet);
        FormFields.ApplyExtent(Extent, _sheet);
    }

    private void MoveChrome(AdvancedTree.AdvancedRow row)
    {
        if (_sheet is null)
            return;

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

        FormFields.ApplyPlace(label, editor, row.Name ?? "", _sheet);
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

    private sealed class Field
    {
        internal Field(string key, PropertyTarget target, PropertyValue stored, AdvancedTree.AdvancedRow row)
        {
            Key = key;
            Target = target;
            Stored = stored;
            Row = row;
        }

        internal string Key { get; }

        internal PropertyTarget Target { get; }

        internal PropertyValue Stored { get; }

        internal AdvancedTree.AdvancedRow Row { get; }
    }
}
