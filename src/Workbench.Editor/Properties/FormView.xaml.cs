using System.Data.Common;
using System.IO;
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

    private readonly Dictionary<string, Field> _draft = new(StringComparer.Ordinal);

    private IList<AdvancedTree.AdvancedRow> _shared = new List<AdvancedTree.AdvancedRow>();

    private FormSheet? _extent;

    private GeometryPrimitive.Target _geometry;

    private string _folder = "";

    private bool _loaded;

    private bool _applying;

    public FormView()
    {
        InitializeComponent();
        _geometry = GeometryPrimitive.Target.Empty;
    }

    internal readonly struct FormKey
    {
        internal FormKey(string key, PropertyTarget value, PropertyTarget layout)
        {
            Key = key ?? "";
            Value = value ?? throw new ArgumentNullException(nameof(value));
            Layout = layout ?? value;
        }

        internal string Key { get; }

        internal PropertyTarget Value { get; }

        internal PropertyTarget Layout { get; }
    }

    internal void Show(
        IReadOnlyList<FormKey> keys,
        FormSheet extent,
        GeometryPrimitive.Target geometry,
        string jobFolder,
        IList<AdvancedTree.AdvancedRow> shared,
        string refusal)
    {
        _extent = extent;
        _geometry = geometry;
        _folder = jobFolder ?? "";
        _shared = shared ?? new List<AdvancedTree.AdvancedRow>();
        if (!_loaded)
        {
            Load(keys);
            _loaded = true;
        }

        if (_draft.Count == 0)
            Refusal.Text = refusal.Length == 0 ? "Property is missing." : refusal;
        else
            Refusal.Text = "";

        Arrange();
    }

    internal void WriteInstance()
    {
        var store = new PropertyStore();
        foreach (var field in _draft.Values)
        {
            if (ReadOnly(field.Key))
                continue;

            if (store.WriteInstance(field.Target, field.Key, field.Value) != 1)
                throw new InvalidOperationException("The value was not saved.");
        }
    }

    internal bool NoteInstance(string key, PropertyValue value)
    {
        if (string.IsNullOrEmpty(key) || value is null)
            return false;

        if (!_draft.TryGetValue(key, out var field))
            return false;

        if (field.Target.Level != PropertyLevel.Instance)
            return false;

        field.Value = value;
        return true;
    }

    private void Load(IReadOnlyList<FormKey> keys)
    {
        _draft.Clear();
        if (keys is null || keys.Count == 0)
            return;

        var store = new PropertyStore();
        foreach (var call in keys)
        {
            if (call.Key.Length == 0)
                continue;

            try
            {
                var value = store.Read(call.Value, call.Key);
                if (value is null)
                    continue;

                var layout = value;
                if (!SameTarget(call.Value, call.Layout))
                {
                    layout = store.Read(call.Layout, call.Key);
                    if (layout is null)
                        continue;
                }

                _draft[call.Key] = new Field(call.Key, call.Value, value, layout);
            }
            catch (Exception error) when (Fault(error))
            {
            }
        }
    }

    private void Arrange()
    {
        foreach (var caption in _captions.Values)
            Detach(caption);

        foreach (var editor in _editors.Values)
            Detach(editor);

        var sheet = LayoutSheet();
        var slots = new List<FormFields.FieldSlot>();
        foreach (var row in sheet.Checked())
        {
            var label = row.Name ?? "";
            if (label.Length == 0 || !_draft.ContainsKey(label))
                continue;

            slots.Add(new FormFields.FieldSlot(label, CaptionFor(label), EditorFor(label)));
        }

        FormFields.Place(Fields, slots, sheet);
        FormFields.ApplyExtent(this, sheet);
    }

    private FormSheet LayoutSheet()
    {
        var rows = new List<AdvancedTree.AdvancedRow>();
        foreach (var field in _draft.Values)
        {
            var layout = field.Layout;
            rows.Add(new AdvancedTree.AdvancedRow
            {
                Name = field.Key,
                OnForm = layout.OnForm != 0,
                FormOrder = layout.FormOrder,
                OrderIndex = layout.OrderIndex,
                ValueType = layout.ValueType ?? "",
                FormWidth = layout.FormWidth ?? "",
                FormHeight = layout.FormHeight ?? "",
                FormX = layout.FormX ?? "",
                FormY = layout.FormY ?? "",
                FormLabelGap = layout.FormLabelGap ?? "",
                FormLeadingGap = layout.FormLeadingGap ?? ""
            });
        }

        var extent = _extent;
        return new FormSheet(rows, extent?.GridWidth ?? "", extent?.GridHeight ?? "");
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

    private Control EditorFor(string label)
    {
        var type = EditorType(label);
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

        editor = FormFields.Create(type, label, Display(label));
        if (editor is TextBox box)
        {
            if (ReadOnly(label))
                box.IsReadOnly = true;
            else
                box.LostFocus += EditorChanged;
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

    private string EditorType(string label)
    {
        if (!_draft.TryGetValue(label, out var field))
            return "";

        var type = field.Value.Type ?? "";
        if (type.Length > 0)
            return type;

        return field.Layout.Type ?? "";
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

            var current = Display(pair.Key);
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
        if (ReadOnly(label))
        {
            ShowValue(label, Display(label));
            return;
        }

        text ??= "";
        if (NameRow(label))
            text = text.Trim();

        if (!_draft.TryGetValue(label, out var field))
            return;

        if (NameRow(label) && text.Length == 0)
        {
            ShowValue(label, Display(label));
            return;
        }

        if (string.Equals(text, field.Shown, StringComparison.Ordinal))
        {
            ShowValue(label, field.Shown);
            return;
        }

        field.Value = WithFormula(field.Value, text);
        CopyShared(label, text);
        ShowValue(label, Display(label));
    }

    private string Display(string label)
    {
        if (!_draft.TryGetValue(label, out var field))
            return "";

        var text = PropertyStoreCompute.Compute(field.Value, DraftValues(), _geometry, _folder);
        field.Shown = text;
        return text;
    }

    private List<PropertyValue> DraftValues()
    {
        var values = new List<PropertyValue>(_draft.Count);
        foreach (var field in _draft.Values)
            values.Add(field.Value);

        return values;
    }

    private void CopyShared(string label, string formula)
    {
        foreach (var row in _shared)
        {
            if (!string.Equals(row.Name, label, StringComparison.Ordinal))
                continue;

            row.Formula = formula;
            return;
        }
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
                if (!string.Equals(text.Text, value, StringComparison.Ordinal))
                    text.Text = value;
            }
        }
        finally
        {
            _applying = false;
        }
    }

    private static PropertyValue WithFormula(PropertyValue value, string formula)
    {
        return new PropertyValue
        {
            Name = value.Name,
            Formula = formula,
            InputUnits = value.InputUnits,
            Units = value.Units,
            ValueType = value.ValueType,
            Input = value.Input,
            Locked = value.Locked,
            AdvancedGroup = value.AdvancedGroup,
            OrderIndex = value.OrderIndex,
            Type = value.Type,
            DecimalPlaces = value.DecimalPlaces,
            Hidden = value.Hidden,
            OnForm = value.OnForm,
            FormOrder = value.FormOrder,
            FormWidth = value.FormWidth,
            FormHeight = value.FormHeight,
            FormX = value.FormX,
            FormY = value.FormY,
            FormLabelGap = value.FormLabelGap,
            FormLeadingGap = value.FormLeadingGap,
            InputCondition = value.InputCondition,
            FormPlacement = value.FormPlacement,
            Label = value.Label,
            Unit = value.Unit
        };
    }

    private static bool SameTarget(PropertyTarget left, PropertyTarget right)
    {
        return left.Level == right.Level
            && string.Equals(left.Id, right.Id, StringComparison.Ordinal)
            && string.Equals(left.JobFolder, right.JobFolder, StringComparison.Ordinal);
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

    private static bool Fault(Exception error)
    {
        return error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException;
    }

    private sealed class Field
    {
        internal Field(string key, PropertyTarget target, PropertyValue value, PropertyValue layout)
        {
            Key = key;
            Target = target;
            Value = value;
            Layout = layout;
            Shown = "";
        }

        internal string Key { get; }

        internal PropertyTarget Target { get; }

        internal PropertyValue Value { get; set; }

        internal PropertyValue Layout { get; }

        internal string Shown { get; set; }
    }
}
