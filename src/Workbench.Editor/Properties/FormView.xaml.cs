using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class FormView : UserControl
{
    private readonly Dictionary<string, TextBlock> _captions = new(StringComparer.Ordinal);

    private readonly Dictionary<string, Control> _editors = new(StringComparer.Ordinal);

    private ObservableCollection<AdvancedTree.AdvancedRow>? _rows;

    private FormBagKind _kind;

    private string _quantity = "0";

    private FormSheet? _sheet;

    private string _toolId = "";

    private string _editing = "";

    private bool _applying;

    public FormView()
    {
        InitializeComponent();
    }

    internal void Show(
        ObservableCollection<AdvancedTree.AdvancedRow> rows,
        FormBagKind kind,
        string quantity,
        string refusal,
        FormSheet sheet,
        string toolId)
    {
        _rows = rows;
        _kind = kind;
        _quantity = string.IsNullOrEmpty(quantity) ? "0" : quantity;
        _sheet = sheet;
        _toolId = toolId ?? "";
        if (rows.Count == 0)
            Refusal.Text = refusal.Length == 0 ? "Property is missing." : refusal;
        else
            Refusal.Text = "";

        Arrange();
    }

    private void Arrange()
    {
        foreach (var caption in _captions.Values)
            Detach(caption);

        foreach (var editor in _editors.Values)
            Detach(editor);

        var sheet = Projection();
        var slots = new List<FormFields.FieldSlot>();
        foreach (var row in sheet.Checked())
        {
            var label = row.Name ?? "";
            if (label.Length == 0)
                continue;

            var stored = Find(label);
            slots.Add(new FormFields.FieldSlot(label, CaptionFor(label), EditorFor(label, stored?.Type ?? "")));
        }

        FormFields.Place(Fields, slots, sheet);
        FormFields.ApplyExtent(this, sheet);
    }

    private FormSheet Projection()
    {
        if (_kind is FormBagKind.DefaultTool or FormBagKind.CustomTool)
            return _sheet ?? new FormSheet(_rows ?? new ObservableCollection<AdvancedTree.AdvancedRow>(), "", "");

        var layout = new List<AdvancedTree.AdvancedRow>();
        var width = "";
        var height = "";
        try
        {
            var catalog = new AppCatalog();
            foreach (var record in catalog.ReadToolProperties(_toolId))
            {
                var label = record.Name ?? "";
                if (record.OnForm == 0 || label.Length == 0 || Find(label) is null)
                    continue;

                layout.Add(LayoutRow(record));
            }

            var grid = catalog.ReadFormGrid(_toolId);
            width = grid.Width;
            height = grid.Height;
        }
        catch (Exception error) when (error is InvalidOperationException
            or System.IO.IOException
            or ArgumentException
            or System.Data.Common.DbException)
        {
        }

        return new FormSheet(layout, width, height);
    }

    private static AdvancedTree.AdvancedRow LayoutRow(PropertyRecord record)
    {
        return new AdvancedTree.AdvancedRow
        {
            Name = record.Name ?? "",
            OnForm = true,
            FormOrder = record.FormOrder,
            OrderIndex = record.OrderIndex,
            ValueType = record.ValueType ?? "",
            FormWidth = record.FormWidth ?? "",
            FormHeight = record.FormHeight ?? "",
            FormX = record.FormX ?? "",
            FormY = record.FormY ?? "",
            FormLabelGap = record.FormLabelGap ?? "",
            FormLeadingGap = record.FormLeadingGap ?? ""
        };
    }

    private static void Detach(FrameworkElement element)
    {
        if (element.Parent is Panel panel)
            panel.Children.Remove(element);

        element.Visibility = Visibility.Collapsed;
    }

    private TextBlock CaptionFor(string label)
    {
        if (_captions.TryGetValue(label, out var caption))
        {
            caption.Text = label;
            return caption;
        }

        caption = new TextBlock
        {
            Text = label,
            VerticalAlignment = VerticalAlignment.Center
        };
        Fields.Children.Add(caption);
        _captions[label] = caption;
        return caption;
    }

    private Control EditorFor(string label, string type)
    {
        if (_editors.TryGetValue(label, out var editor) && FormFields.Same(editor, type))
        {
            ShowValue(label, Display(label));
            return editor;
        }

        if (editor is not null)
        {
            Detach(editor);
            _editors.Remove(label);
        }

        editor = FormFields.Create(type, label, Shown(label, Display(label)));
        if (editor is TextBox box)
        {
            if (ReadOnly(label))
                box.IsReadOnly = true;
            else
            {
                box.GotFocus += EditorFocus;
                box.LostFocus += EditorChanged;
            }
        }
        else if (editor is CheckBox check)
        {
            if (ReadOnly(label))
                check.IsEnabled = false;
            else
                check.Click += EditorChanged;
        }
        else if (ColorField.Owns(editor))
        {
            if (ReadOnly(label))
                editor.IsHitTestVisible = false;
            else
                editor.PreviewMouseLeftButtonDown += PickColor;
        }

        Fields.Children.Add(editor);
        _editors[label] = editor;
        return editor;
    }

    private void EditorFocus(object sender, RoutedEventArgs e)
    {
        if (_applying || sender is not Control editor)
            return;

        foreach (var pair in _editors)
        {
            if (!ReferenceEquals(pair.Value, editor))
                continue;

            _editing = pair.Key;
            ShowValue(pair.Key, Find(pair.Key)?.Formula ?? "");
            return;
        }
    }

    private void PickColor(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (_applying || sender is not Control editor)
            return;

        foreach (var pair in _editors)
        {
            if (!ReferenceEquals(pair.Value, editor))
                continue;

            var current = Find(pair.Key)?.Formula ?? "";
            if (!ColorField.TryPick(Window.GetWindow(this), current, out var hex))
                return;

            Store(pair.Key, hex);
            return;
        }
    }

    private void EditorChanged(object sender, RoutedEventArgs e)
    {
        if (_applying || sender is not Control editor)
            return;

        foreach (var pair in _editors)
        {
            if (!ReferenceEquals(pair.Value, editor))
                continue;

            Store(pair.Key, FormFields.Read(editor));
            return;
        }
    }

    private void Store(string label, string text)
    {
        _editing = "";
        if (ReadOnly(label))
        {
            ShowValue(label, Display(label));
            return;
        }

        text ??= "";
        if (NameRow(label))
            text = text.Trim();

        if (NameRow(label) && text.Length == 0)
        {
            ShowValue(label, Display(label));
            return;
        }

        var row = Find(label);
        if (row is null)
            return;

        row.Formula = text;
        if (Window.GetWindow(this) is PropertiesDialog dialog)
            dialog.Recompute();

        ShowValue(label, Find(label)?.Result ?? "");
    }

    private string Shown(string label, string? value)
    {
        var text = value ?? "";
        if (string.Equals(_editing, label, StringComparison.Ordinal))
            return text;

        var row = Find(label);
        if (!NumberRow(row))
            return text;

        return NumberField.Present(text, row?.Formula, row?.DecimalPlaces ?? 0);
    }

    private bool NumberRow(AdvancedTree.AdvancedRow? row)
    {
        if (row is null)
            return false;

        return NumberField.Matches(row.Type);
    }

    private string Display(string label)
    {
        if (string.Equals(label, AppCatalog.ScaffoldTakeoff, StringComparison.Ordinal))
            return _quantity;

        if (string.Equals(_editing, label, StringComparison.Ordinal))
            return Find(label)?.Formula ?? "";

        return Find(label)?.Result ?? "";
    }

    private AdvancedTree.AdvancedRow? Find(string label)
    {
        if (_rows is null)
            return null;

        foreach (var row in _rows)
        {
            if (string.Equals(row.Name, label, StringComparison.Ordinal))
                return row;
        }

        return null;
    }

    private void ShowValue(string label, string value)
    {
        if (!_editors.TryGetValue(label, out var editor))
            return;

        _applying = true;
        try
        {
            if (ColorField.Owns(editor))
                ColorField.Paint(editor, value);
            else if (editor is CheckBox box)
                box.IsChecked = string.Equals(value, "1", StringComparison.Ordinal);
            else if (editor is TextBox text)
            {
                var shown = Shown(label, value);
                if (!string.Equals(text.Text, shown, StringComparison.Ordinal))
                    text.Text = shown;
            }
        }
        finally
        {
            _applying = false;
        }
    }

    private static bool ReadOnly(string label)
    {
        return string.Equals(label, AppCatalog.ScaffoldTakeoff, StringComparison.Ordinal)
            || GeometryPrimitive.Is(label);
    }

    private static bool NameRow(string label)
    {
        return string.Equals(label, AppCatalog.ScaffoldName, StringComparison.Ordinal);
    }
}
