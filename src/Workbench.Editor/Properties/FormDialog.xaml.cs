using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

internal enum FormBagKind
{
    DefaultTool,
    CustomTool,
    NewInstance,
    ExistingInstance
}

internal sealed class FormBag
{
    public IReadOnlyList<PropertyKey> Keys { get; init; } = Array.Empty<PropertyKey>();
}

public partial class FormDialog : Window
{
    private readonly IReadOnlyList<PropertyKey> _keys;

    private IReadOnlyList<PropertyKey> _shown;

    private readonly IDictionary<string, string> _values;

    private readonly string _quantity;

    private readonly FormBagKind _kind;

    private readonly string _toolId;

    private readonly List<PropertyRecord> _defaultRows = new();

    private readonly Dictionary<string, TextBlock> _captions = new(StringComparer.Ordinal);

    private readonly Dictionary<string, Control> _editors = new(StringComparer.Ordinal);

    private FormDialog(
        IReadOnlyList<PropertyKey> keys,
        IDictionary<string, string> values,
        string refusal,
        string quantity,
        FormBagKind kind,
        string toolId,
        Window owner)
    {
        InitializeComponent();
        FormFields.ApplyPadding(Fields);
        _keys = keys;
        _values = values;
        _quantity = quantity;
        _kind = kind;
        _toolId = toolId ?? "";
        _shown = ReadShown();
        if (owner.IsVisible)
        {
            Owner = owner;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        LoadFields(refusal);
        if (owner is MainWindow main)
            main.AttachForm(this);
    }

    protected override void OnClosed(EventArgs e)
    {
        if (Owner is MainWindow window)
            window.DetachForm(this);

        base.OnClosed(e);
    }

    internal static bool Show(
        Window owner,
        IReadOnlyList<PropertyKey> keys,
        IDictionary<string, string> values,
        string refusal,
        string quantity,
        FormBagKind kind,
        string toolId)
    {
        var dialog = new FormDialog(
            keys,
            values,
            refusal,
            string.IsNullOrEmpty(quantity) ? "0" : quantity,
            kind,
            toolId,
            owner);
        return dialog.ShowDialog() == true;
    }

    private void LoadFields(string refusal)
    {
        if (_shown.Count == 0)
        {
            Refusal.Text = refusal.Length == 0 ? "Property is missing." : refusal;
            OkButton.IsEnabled = false;
        }

        Arrange();
    }

    internal void ApplySurface()
    {
        _shown = ReadShown();
        Arrange();
    }

    private IReadOnlyList<PropertyKey> ReadShown()
    {
        var shown = new List<PropertyKey>();
        _defaultRows.Clear();
        try
        {
            if (_kind == FormBagKind.ExistingInstance)
                ReadInstance(shown);
            else if (_kind == FormBagKind.NewInstance)
                ReadRecords(shown, new AppCatalog().ReadToolProperties(_toolId));
            else if (_kind == FormBagKind.CustomTool)
                ReadRecords(shown, new AppCatalog().ReadToolBag(_toolId));
            else
                ReadDefault(shown);
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
        }

        return shown;
    }

    private void ReadDefault(List<PropertyKey> shown)
    {
        foreach (var row in new AppCatalog().ReadToolProperties(_toolId))
        {
            if (row is null || string.IsNullOrEmpty(row.Label))
                continue;

            _defaultRows.Add(row);
        }

        ReadRecords(shown, _defaultRows);
    }

    private void ReadInstance(List<PropertyKey> shown)
    {
        var instance = FormOpener.Instance;
        if (instance is null || string.IsNullOrEmpty(instance.Id))
            return;

        if (!JobStore.IsOpen || string.IsNullOrWhiteSpace(JobStore.OpenFolder))
            return;

        var path = Path.Combine(JobStore.OpenFolder, "project.sqlite");
        foreach (var pair in new GeometryStore(path).ReadInstanceBag(instance.Id))
        {
            var label = pair.Key ?? "";
            if (label.Length == 0 || label.StartsWith("!", StringComparison.Ordinal))
                continue;

            shown.Add(Field(label, TypeOf(label)));
            if (ColumnKey(label) && _values.ContainsKey(label))
                continue;

            _values[label] = pair.Value ?? "";
        }

        foreach (var label in new[] { "!LinearTotal", "!PointCount", "!SegmentCount" })
        {
            shown.Add(Field(label, "Number"));
            _values[label] = InstancePrimitives.Value(label).ToString(CultureInfo.InvariantCulture);
        }
    }

    private void ReadRecords(List<PropertyKey> shown, IReadOnlyList<PropertyRecord> rows)
    {
        foreach (var row in rows)
        {
            if (row is null || string.IsNullOrEmpty(row.Label))
                continue;

            shown.Add(Field(row.Label, row.ValueType ?? ""));
            if (ColumnKey(row.Label) && _values.ContainsKey(row.Label))
                continue;

            _values[row.Label] = row.Formula ?? "";
        }
    }

    private string TypeOf(string label)
    {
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

    private static bool ColumnKey(string label)
    {
        return string.Equals(label, AppCatalog.ScaffoldName, StringComparison.Ordinal)
            || string.Equals(label, AppCatalog.ScaffoldColor, StringComparison.Ordinal);
    }

    internal void ReturnForward()
    {
        if (!IsLoaded)
            return;

        var dialog = new WindowInteropHelper(this).Handle;
        if (dialog != IntPtr.Zero)
            SetWindowPos(dialog, IntPtr.Zero, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpShowWindow);

        Activate();
    }

    private void Arrange()
    {
        foreach (var caption in _captions.Values)
            Detach(caption);

        foreach (var editor in _editors.Values)
            Detach(editor);

        var slots = new List<FormFields.FieldSlot>(_shown.Count);
        foreach (var key in _shown)
        {
            var editor = EditorFor(key);
            slots.Add(new FormFields.FieldSlot(key.Key, CaptionFor(key), editor));
        }

        FormFields.Place(Fields, slots);
        FormFields.PlaceButtons(Fields, new List<FormFields.ButtonSlot>
        {
            new(FormFields.AdvancedButton, AdvancedButton),
            new(FormFields.OkButton, OkButton),
            new(FormFields.CancelButton, CancelButton)
        });
        Refusal.HorizontalAlignment = HorizontalAlignment.Stretch;
        Refusal.VerticalAlignment = VerticalAlignment.Bottom;
        Refusal.Margin = new Thickness(0, 0, 0, FormFields.ButtonBand());
        FormFields.ApplyExtent(this);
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
            return editor;

        var value = string.Equals(key.Key, AppCatalog.ScaffoldTakeoff, StringComparison.Ordinal)
            ? _quantity
            : Read(key.Key);
        editor = FormFields.Create(key, value);
        Fields.Children.Add(editor);
        _editors[key.Key] = editor;
        return editor;
    }

    private void AcceptClick(object sender, RoutedEventArgs e)
    {
        WriteFields();
        if (_kind == FormBagKind.CustomTool)
            WriteToolFormulas();
        else if (_kind == FormBagKind.DefaultTool)
            WriteDefaultFormulas();
        else if (_kind == FormBagKind.ExistingInstance && !WriteExistingInstance())
            return;

        _values.Remove(AppCatalog.ScaffoldTakeoff);
        DropComputed();
        DialogResult = true;
    }

    private void AdvancedClick(object sender, RoutedEventArgs e)
    {
        WriteFields();
        FlushBag();
        if (Owner is not MainWindow window)
            return;

        window.OpenAdvanced(new FormBag
        {
            Keys = _keys
        });
        DropBehind(window);
    }

    private void DropBehind(Window window)
    {
        var dialog = new WindowInteropHelper(this).Handle;
        var owner = new WindowInteropHelper(window).Handle;
        if (dialog == IntPtr.Zero || owner == IntPtr.Zero)
            return;

        SetWindowLongPtr(dialog, HwndParent, IntPtr.Zero);
        SetWindowPos(dialog, owner, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
        EnableWindow(owner, true);
        window.Activate();
    }

    private void FlushBag()
    {
        if (_kind == FormBagKind.CustomTool)
            WriteToolFormulas();
        else if (_kind == FormBagKind.DefaultTool)
            WriteDefaultFormulas();
        else if (_kind == FormBagKind.ExistingInstance)
            WriteInstanceValues();
    }

    private void WriteToolFormulas()
    {
        if (_toolId.Length == 0)
            return;

        try
        {
            var catalog = new AppCatalog();
            foreach (var row in catalog.ReadToolBag(_toolId))
            {
                if (row is null || string.IsNullOrEmpty(row.Label))
                    continue;

                if (FormOpener.GridWrote(row.Label))
                    continue;

                if (ColumnKey(row.Label))
                    continue;

                if (!_values.TryGetValue(row.Label, out var text))
                    continue;

                if (string.Equals(text ?? "", row.Formula ?? "", StringComparison.Ordinal))
                    continue;

                catalog.UpdateToolBagFormula(_toolId, row.Label, text ?? "");
            }
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
        }
    }

    private void WriteDefaultFormulas()
    {
        if (_defaultRows.Count == 0)
            return;

        try
        {
            var catalog = new AppCatalog();
            foreach (var row in _defaultRows)
            {
                if (row is null || string.IsNullOrEmpty(row.Group) || string.IsNullOrEmpty(row.Label))
                    continue;

                if (FormOpener.GridWrote(row.Label))
                    continue;

                if (ColumnKey(row.Label))
                    continue;

                if (string.Equals(row.Label, AppCatalog.ScaffoldTakeoff, StringComparison.Ordinal))
                    continue;

                if (!_values.TryGetValue(row.Label, out var text))
                    continue;

                if (string.Equals(text ?? "", row.Formula ?? "", StringComparison.Ordinal))
                    continue;

                var formula = text ?? "";
                var written = catalog.WriteDefaultProperty(
                    new PropertyRecord
                    {
                        Group = row.Group,
                        Label = row.Label,
                        Formula = formula
                    },
                    "Formula");
                if (written != 0)
                    row.Formula = formula;
            }
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
        }
    }

    private bool WriteExistingInstance()
    {
        var instance = FormOpener.Instance;
        if (instance is null || string.IsNullOrEmpty(instance.Id))
            return true;

        if (!JobStore.IsOpen || string.IsNullOrWhiteSpace(JobStore.OpenFolder))
        {
            MessageBox.Show(this, "Job is not open.", "Instance", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        try
        {
            var path = Path.Combine(JobStore.OpenFolder, "project.sqlite");
            var store = new GeometryStore(path);
            var stored = store.ReadInstanceBag(instance.Id);
            var write = new Dictionary<string, string>(StringComparer.Ordinal);
            _values.TryGetValue(AppCatalog.ScaffoldName, out var entered);
            var typed = (entered ?? "").Trim();
            stored.TryGetValue(AppCatalog.ScaffoldName, out var storedName);
            var nameValue = typed.Length == 0 ? storedName ?? "" : typed;
            if (!FormOpener.GridWrote(AppCatalog.ScaffoldName))
                write[AppCatalog.ScaffoldName] = nameValue;

            if (!FormOpener.GridWrote(AppCatalog.ScaffoldColor))
            {
                if (_values.TryGetValue(AppCatalog.ScaffoldColor, out var editedColor))
                    write[AppCatalog.ScaffoldColor] = editedColor ?? "";
                else if (stored.TryGetValue(AppCatalog.ScaffoldColor, out var storedColor))
                    write[AppCatalog.ScaffoldColor] = storedColor ?? "";
                else
                    write[AppCatalog.ScaffoldColor] = "";
            }

            foreach (var pair in _values)
            {
                if (ColumnKey(pair.Key)
                    || string.Equals(pair.Key, AppCatalog.ScaffoldTakeoff, StringComparison.Ordinal)
                    || pair.Key.StartsWith("!", StringComparison.Ordinal))
                    continue;

                var next = pair.Value ?? "";
                if (FormOpener.GridWrote(pair.Key))
                    continue;

                if (stored.TryGetValue(pair.Key, out var current)
                    && string.Equals(current ?? "", next, StringComparison.Ordinal))
                    continue;

                write[pair.Key] = next;
            }

            store.WriteInstanceBag(instance.Id, write);
            return true;
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            MessageBox.Show(this, error.Message, "Instance", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
    }

    private void WriteInstanceValues()
    {
        var instance = FormOpener.Instance;
        if (instance is null || string.IsNullOrEmpty(instance.Id))
            return;

        if (!JobStore.IsOpen || string.IsNullOrWhiteSpace(JobStore.OpenFolder))
            return;

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in _shown)
        {
            if (ColumnKey(row.Key)
                || string.Equals(row.Key, AppCatalog.ScaffoldTakeoff, StringComparison.Ordinal)
                || row.Key.StartsWith("!", StringComparison.Ordinal)
                || !_values.TryGetValue(row.Key, out var text))
                continue;

            if (FormOpener.GridWrote(row.Key))
                continue;

            values[row.Key] = text ?? "";
        }

        try
        {
            var path = Path.Combine(JobStore.OpenFolder, "project.sqlite");
            new GeometryStore(path).WriteInstanceBag(instance.Id, values);
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
        }
    }

    private void WriteFields()
    {
        foreach (var pair in _editors)
        {
            if (pair.Value.Visibility != Visibility.Visible)
                continue;

            if (string.Equals(pair.Key, AppCatalog.ScaffoldTakeoff, StringComparison.Ordinal))
                continue;

            if (pair.Key.StartsWith("!", StringComparison.Ordinal) && _kind != FormBagKind.DefaultTool)
                continue;

            if (BoolField.Owns(pair.Value))
                Write(pair.Key, BoolField.Read(pair.Value));
            else if (pair.Value is TextBox text)
                Write(pair.Key, text.Text ?? "");
        }
    }

    private void DropComputed()
    {
        var drop = new List<string>();
        foreach (var key in _values.Keys)
        {
            if (key.StartsWith("!", StringComparison.Ordinal))
                drop.Add(key);
        }

        foreach (var key in drop)
            _values.Remove(key);
    }

    private string Read(string key)
    {
        return _values.TryGetValue(key, out var value) ? value : "";
    }

    private void Write(string key, string value)
    {
        if (_shown.Any(row => string.Equals(row.Key, key, StringComparison.Ordinal)))
            _values[key] = value;
    }

    private const int HwndParent = -8;

    private const uint SwpNoMove = 0x0002;

    private const uint SwpNoSize = 0x0001;

    private const uint SwpNoActivate = 0x0010;

    private const uint SwpShowWindow = 0x0040;

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int index, IntPtr value);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(
        IntPtr hWnd,
        IntPtr hWndInsertAfter,
        int x,
        int y,
        int cx,
        int cy,
        uint flags);

    [DllImport("user32.dll")]
    private static extern bool EnableWindow(IntPtr hWnd, bool enable);
}
