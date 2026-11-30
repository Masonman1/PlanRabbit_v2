using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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

    private readonly IDictionary<string, string>? _caller;

    private IReadOnlyList<PropertyKey> _shown;

    private readonly string _quantity;

    private readonly FormBagKind _kind;

    private readonly string _toolId;

    private readonly GeometryInstance? _instance;

    private readonly string _folder;

    private readonly Dictionary<string, TextBlock> _captions = new(StringComparer.Ordinal);

    private readonly Dictionary<string, Control> _editors = new(StringComparer.Ordinal);

    private bool _applying;

    private bool _closed;

    private FormDialog(
        IReadOnlyList<PropertyKey> keys,
        IDictionary<string, string>? caller,
        string refusal,
        string quantity,
        FormBagKind kind,
        string toolId,
        GeometryInstance? instance,
        Window owner,
        string folder)
    {
        InitializeComponent();
        FormFields.ApplyPadding(Fields);
        _keys = keys;
        _caller = caller;
        _quantity = quantity;
        _kind = kind;
        _toolId = toolId ?? "";
        _instance = instance;
        _folder = folder ?? "";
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

    internal FormBagKind Kind => _kind;

    internal string ToolId => _toolId;

    internal string InstanceId => _instance?.Id ?? "";

    internal GeometryInstance? Instance => _instance;

    internal static FormDialog? Open()
    {
        var app = Application.Current;
        if (app is null)
            return null;

        foreach (Window window in app.Windows)
        {
            if (window is FormDialog dialog && dialog.IsLoaded && dialog.IsVisible && !dialog._closed)
                return dialog;
        }

        return null;
    }

    protected override void OnClosed(EventArgs e)
    {
        _closed = true;
        if (Owner is MainWindow window)
            window.DetachForm(this);

        base.OnClosed(e);
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        Refresh();
    }

    internal static bool Show(
        Window owner,
        IReadOnlyList<PropertyKey> keys,
        string refusal,
        string quantity,
        FormBagKind kind,
        string toolId,
        GeometryInstance? instance,
        IDictionary<string, string>? caller,
        string folder)
    {
        var dialog = new FormDialog(
            keys,
            caller,
            refusal,
            string.IsNullOrEmpty(quantity) ? "0" : quantity,
            kind,
            toolId,
            instance,
            owner,
            folder);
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
        try
        {
            if (_kind == FormBagKind.ExistingInstance)
                ReadInstance(shown);
            else if (_kind == FormBagKind.NewInstance)
                ReadRecords(shown, new AppCatalog().ReadToolProperties(_toolId));
            else if (_kind == FormBagKind.CustomTool)
                ReadRecords(shown, new AppCatalog().ReadToolBag(_toolId));
            else
                ReadRecords(shown, new AppCatalog().ReadToolProperties(_toolId));
        }
        catch (Exception error) when (Fault(error))
        {
        }

        return shown;
    }

    private void ReadInstance(List<PropertyKey> shown)
    {
        if (_instance is null || string.IsNullOrEmpty(_instance.Id))
            return;

        var store = OpenStore();
        if (store is null)
            return;

        foreach (var row in store.ReadInstanceProperties(_instance.Id))
        {
            var label = row.Label ?? "";
            if (label.Length == 0 || label.StartsWith("!", StringComparison.Ordinal))
                continue;

            shown.Add(Field(label, TypeOf(label)));
        }

        foreach (var label in new[] { "!LinearTotal", "!PointCount", "!SegmentCount" })
            shown.Add(Field(label, "Number"));
    }

    private void ReadRecords(List<PropertyKey> shown, IReadOnlyList<PropertyRecord> rows)
    {
        foreach (var row in rows)
        {
            if (row is null || string.IsNullOrEmpty(row.Label))
                continue;

            shown.Add(Field(row.Label, row.ValueType ?? ""));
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
        {
            if (TryRead(key.Key, out var fresh, false))
                ShowValue(key.Key, fresh);

            return editor;
        }

        var value = "";
        if (TryRead(key.Key, out var stored, false))
            value = stored;

        editor = FormFields.Create(key, value);
        if (editor is TextBox box)
        {
            if (Skipped(key.Key))
                box.IsReadOnly = true;

            box.LostFocus += EditorChanged;
            if (ColorField.Matches(key.ValueType))
                box.TextChanged += EditorChanged;
        }
        else if (editor is CheckBox check)
        {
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

    private void AcceptClick(object sender, RoutedEventArgs e)
    {
        if (!CommitFocused())
            return;

        DialogResult = true;
    }

    private void AdvancedClick(object sender, RoutedEventArgs e)
    {
        if (!CommitFocused())
            return;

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

    private bool CommitFocused()
    {
        if (Keyboard.FocusedElement is not Control focused)
            return true;

        foreach (var pair in _editors)
        {
            if (!ReferenceEquals(pair.Value, focused))
                continue;

            return Store(pair.Key, EditorText(focused));
        }

        return true;
    }

    private void Refresh()
    {
        if (_applying)
            return;

        foreach (var pair in _editors)
        {
            if (!TryRead(pair.Key, out var stored, false))
                continue;

            ShowValue(pair.Key, stored);
        }
    }

    private bool Store(string label, string text)
    {
        if (string.IsNullOrEmpty(label) || !_editors.TryGetValue(label, out var editor))
            return true;

        if (editor.Visibility != Visibility.Visible)
            return true;

        if (!TryRead(label, out var current, true))
            return false;

        if (Skipped(label))
        {
            ShowValue(label, current);
            return true;
        }

        text ??= "";
        if (ToolName(label) || InstanceName(label))
            text = text.Trim();

        if (string.Equals(current, text, StringComparison.Ordinal))
            return true;

        if ((ToolName(label) || InstanceName(label)) && text.Length == 0)
        {
            ShowValue(label, current);
            return true;
        }

        try
        {
            var written = Write(label, text);
            if (written == 0)
            {
                if (TryRead(label, out var kept, false))
                    ShowValue(label, kept);

                MessageBox.Show(this, "The value was not saved.", "Form", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
        }
        catch (Exception error) when (Fault(error))
        {
            if (TryRead(label, out var kept, false))
                ShowValue(label, kept);

            var message = string.IsNullOrEmpty(error.Message) ? "The value was not saved." : error.Message;
            MessageBox.Show(this, message, "Form", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        if (!TryRead(label, out var stored, true))
            return false;

        ShowValue(label, stored);
        if (ToolName(label) && _caller is not null)
            _caller[AppCatalog.ScaffoldName] = stored;

        return true;
    }

    private int Write(string label, string text)
    {
        if (ToolName(label))
            return new AppCatalog().WriteToolName(_toolId, text);

        if (_kind == FormBagKind.ExistingInstance)
        {
            var store = OpenStore();
            if (store is null)
                throw new InvalidOperationException("Job is not open.");

            var id = _instance?.Id ?? "";
            if (id.Length == 0)
                return 0;

            store.WriteInstanceBag(id, new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [label] = text
            });
            return 1;
        }

        if (_kind == FormBagKind.CustomTool)
            return new AppCatalog().UpdateToolBagFormula(_toolId, label, text);

        var row = DefaultRow(label);
        if (row is null)
            return 0;

        row.Formula = text;
        return new AppCatalog().WriteDefaultProperty(row, "Formula");
    }

    private string StoredValue(string label)
    {
        if (string.Equals(label, AppCatalog.ScaffoldTakeoff, StringComparison.Ordinal))
            return _quantity;

        if (label.StartsWith("!", StringComparison.Ordinal))
            return InstancePrimitives.Value(label, _instance).ToString(CultureInfo.InvariantCulture);

        if (ToolName(label))
            return new AppCatalog().ReadToolName(_toolId);

        if (_kind == FormBagKind.ExistingInstance)
        {
            var store = OpenStore();
            if (store is null || _instance is null || string.IsNullOrEmpty(_instance.Id))
                return "";

            return store.ReadBagValue(_instance.Id, label);
        }

        if (_kind == FormBagKind.CustomTool)
            return new AppCatalog().ReadToolBagRow(_toolId, label)?.Formula ?? "";

        return DefaultRow(label)?.Formula ?? "";
    }

    private PropertyRecord? DefaultRow(string label)
    {
        PropertyRecord? found = null;
        foreach (var row in new AppCatalog().ReadToolProperties(_toolId))
        {
            if (row is null || !string.Equals(row.Label, label, StringComparison.Ordinal))
                continue;

            found = row;
        }

        return found;
    }

    private bool TryRead(string label, out string value, bool report)
    {
        try
        {
            value = StoredValue(label);
            return true;
        }
        catch (Exception error) when (Fault(error))
        {
            value = "";
            if (report)
            {
                var message = string.IsNullOrEmpty(error.Message) ? "The value was not saved." : error.Message;
                MessageBox.Show(this, message, "Form", MessageBoxButton.OK, MessageBoxImage.Warning);
            }

            return false;
        }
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

    private static bool Skipped(string label)
    {
        return string.Equals(label, AppCatalog.ScaffoldTakeoff, StringComparison.Ordinal)
            || label.StartsWith("!", StringComparison.Ordinal);
    }

    private bool ToolName(string label)
    {
        return _kind != FormBagKind.ExistingInstance
            && string.Equals(label, AppCatalog.ScaffoldName, StringComparison.Ordinal);
    }

    private bool InstanceName(string label)
    {
        return _kind == FormBagKind.ExistingInstance
            && string.Equals(label, AppCatalog.ScaffoldName, StringComparison.Ordinal);
    }

    private GeometryStore? OpenStore()
    {
        if (_folder.Length == 0)
            return null;

        return new GeometryStore(Path.Combine(_folder, "project.sqlite"));
    }

    private static bool Fault(Exception error)
    {
        return error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException;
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
