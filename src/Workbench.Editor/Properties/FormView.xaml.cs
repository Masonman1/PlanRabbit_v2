using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class FormView : UserControl
{
    private readonly Dictionary<string, TextBlock> _captions = new(StringComparer.Ordinal);

    private readonly Dictionary<string, Control> _editors = new(StringComparer.Ordinal);

    private ObservableCollection<AdvancedTree.AdvancedRow>? _rows;

    private ComputeTarget _target = ComputeTarget.Empty;

    private FormBagKind _kind;

    private string _quantity = "0";

    private IReadOnlyList<PropertyKey> _keys = Array.Empty<PropertyKey>();

    private Action<string>? _toolName;

    private Func<string>? _readToolName;

    private FormSheet? _sheet;

    private string _toolId = "";

    private bool _applying;

    public FormView()
    {
        InitializeComponent();
    }

    internal void Show(
        ObservableCollection<AdvancedTree.AdvancedRow> rows,
        ComputeTarget target,
        FormBagKind kind,
        string quantity,
        IReadOnlyList<PropertyKey> keys,
        string refusal,
        Func<string> readToolName,
        Action<string> writeToolName,
        FormSheet sheet,
        string toolId)
    {
        _rows = rows;
        _target = target;
        _kind = kind;
        _quantity = string.IsNullOrEmpty(quantity) ? "0" : quantity;
        _keys = keys ?? Array.Empty<PropertyKey>();
        _readToolName = readToolName;
        _toolName = writeToolName;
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

            var key = Field(label, TypeOf(label, row.ValueType));
            slots.Add(new FormFields.FieldSlot(label, CaptionFor(key), EditorFor(key)));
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
                var label = record.Label ?? "";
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

        foreach (var label in new[] { "!LinearTotal", "!PointCount", "!SegmentCount" })
        {
            if (Find(label) is not null)
                continue;

            layout.Add(new AdvancedTree.AdvancedRow
            {
                Name = label,
                OnForm = true,
                ValueType = "Number"
            });
        }

        return new FormSheet(layout, width, height);
    }

    private static AdvancedTree.AdvancedRow LayoutRow(PropertyRecord record)
    {
        return new AdvancedTree.AdvancedRow
        {
            Name = record.Label ?? "",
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

    private TextBlock CaptionFor(PropertyKey key)
    {
        var label = string.IsNullOrEmpty(key.Label) ? key.Key : key.Label;
        if (_captions.TryGetValue(key.Key, out var caption))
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
        _captions[key.Key] = caption;
        return caption;
    }

    private Control EditorFor(PropertyKey key)
    {
        if (_editors.TryGetValue(key.Key, out var editor))
        {
            ShowValue(key.Key, Display(key.Key));
            return editor;
        }

        editor = FormFields.Create(key, Display(key.Key));
        if (editor is TextBox box)
        {
            if (ReadOnly(key.Key))
                box.IsReadOnly = true;
            else
            {
                box.LostFocus += EditorChanged;
                if (ColorField.Matches(key.ValueType))
                    box.TextChanged += EditorChanged;
            }
        }
        else if (editor is CheckBox check)
        {
            if (ReadOnly(key.Key))
                check.IsEnabled = false;
            else
                check.Click += EditorChanged;
        }

        Fields.Children.Add(editor);
        _editors[key.Key] = editor;
        return editor;
    }

    private void EditorChanged(object sender, RoutedEventArgs e)
    {
        if (_applying || sender is not Control editor)
            return;

        foreach (var pair in _editors)
        {
            if (!ReferenceEquals(pair.Value, editor))
                continue;

            Store(pair.Key, EditorText(editor));
            return;
        }
    }

    private void Store(string label, string text)
    {
        if (ReadOnly(label))
        {
            ShowValue(label, Display(label));
            return;
        }

        text ??= "";
        if (ToolName(label) || InstanceName(label))
            text = text.Trim();

        if ((ToolName(label) || InstanceName(label)) && text.Length == 0)
        {
            ShowValue(label, Display(label));
            return;
        }

        if (ToolName(label))
        {
            _toolName?.Invoke(text);
            ShowValue(label, text);
            return;
        }

        var row = Find(label);
        if (row is null)
            return;

        row.Formula = text;
        if (Window.GetWindow(this) is PropertiesDialog dialog)
            dialog.Recompute();

        ShowValue(label, text);
    }

    private string Display(string label)
    {
        if (string.Equals(label, AppCatalog.ScaffoldTakeoff, StringComparison.Ordinal))
            return _quantity;

        if (label.StartsWith("!", StringComparison.Ordinal))
            return InstancePrimitives.Value(label, _target.Instance).ToString(CultureInfo.InvariantCulture);

        if (ToolName(label))
            return _readToolName?.Invoke() ?? "";

        return Find(label)?.Formula ?? "";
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

    private string TypeOf(string label, string stored)
    {
        if (!string.IsNullOrEmpty(stored))
            return stored;

        foreach (var key in _keys)
        {
            if (string.Equals(key.Key, label, StringComparison.Ordinal))
                return key.ValueType ?? "";
        }

        return "";
    }

    private static PropertyKey Field(string label, string valueType)
    {
        return new PropertyKey
        {
            Key = label,
            Label = label,
            ValueType = valueType
        };
    }

    private void ShowValue(string label, string value)
    {
        if (!_editors.TryGetValue(label, out var editor))
            return;

        _applying = true;
        try
        {
            if (editor is CheckBox box)
                box.IsChecked = string.Equals(value, "1", StringComparison.Ordinal);
            else if (editor is TextBox text && !string.Equals(text.Text, value ?? "", StringComparison.Ordinal))
                text.Text = value ?? "";
        }
        finally
        {
            _applying = false;
        }
    }

    private static string EditorText(Control editor)
    {
        if (BoolField.Owns(editor))
            return BoolField.Read(editor);

        return editor is TextBox text ? text.Text ?? "" : "";
    }

    private static bool ReadOnly(string label)
    {
        return string.Equals(label, AppCatalog.ScaffoldTakeoff, StringComparison.Ordinal)
            || label.StartsWith("!", StringComparison.Ordinal);
    }

    private bool ToolName(string label)
    {
        return _kind is FormBagKind.DefaultTool or FormBagKind.CustomTool
            && string.Equals(label, AppCatalog.ScaffoldName, StringComparison.Ordinal);
    }

    private bool InstanceName(string label)
    {
        return _kind is FormBagKind.NewInstance or FormBagKind.ExistingInstance
            && string.Equals(label, AppCatalog.ScaffoldName, StringComparison.Ordinal);
    }
}
