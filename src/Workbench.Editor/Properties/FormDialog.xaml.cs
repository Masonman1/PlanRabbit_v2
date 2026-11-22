using System.Data.Common;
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
    public FormBagKind? Kind { get; init; }

    public IReadOnlyList<PropertyKey> Keys { get; init; } = Array.Empty<PropertyKey>();

    public IReadOnlyDictionary<string, string> Values { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);
}

public partial class FormDialog : Window
{
    private readonly IReadOnlyList<PropertyKey> _keys;

    private IReadOnlyList<PropertyKey> _shown;

    private readonly IDictionary<string, string> _values;

    private readonly string _quantity;

    private readonly FormBagKind _kind;

    private readonly Dictionary<string, TextBlock> _captions = new(StringComparer.Ordinal);

    private readonly Dictionary<string, Control> _editors = new(StringComparer.Ordinal);

    private FormDialog(
        IReadOnlyList<PropertyKey> keys,
        IDictionary<string, string> values,
        string refusal,
        string quantity,
        FormBagKind kind,
        Window owner)
    {
        InitializeComponent();
        FormFields.ApplyPadding(Fields);
        _keys = keys;
        _values = values;
        _quantity = quantity;
        _kind = kind;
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
        FormBagKind kind)
    {
        var dialog = new FormDialog(
            keys,
            values,
            refusal,
            string.IsNullOrEmpty(quantity) ? "0" : quantity,
            kind,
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

    private static IReadOnlyList<PropertyKey> ReadShown()
    {
        var shown = new List<PropertyKey>();
        try
        {
            foreach (var row in new AppCatalog().ReadProperties())
            {
                if (row is null || string.IsNullOrEmpty(row.Key) || row.Input == 0 || !BagLayer(row.Layer))
                    continue;

                shown.Add(new PropertyKey
                {
                    Key = row.Key,
                    Label = row.Label ?? "",
                    ValueType = row.ValueType ?? ""
                });
            }
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
        }

        return shown;
    }

    private static bool BagLayer(string? layer)
    {
        return string.Equals(layer, "Base", StringComparison.Ordinal)
            || string.Equals(layer, "Takeoff", StringComparison.Ordinal)
            || string.Equals(layer, "Linear", StringComparison.Ordinal);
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
        _values.Remove(AppCatalog.ScaffoldTakeoff);
        DialogResult = true;
    }

    private void AdvancedClick(object sender, RoutedEventArgs e)
    {
        WriteFields();
        if (Owner is not MainWindow window)
            return;

        var shown = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in _values)
            shown[pair.Key] = pair.Value ?? "";

        shown[AppCatalog.ScaffoldTakeoff] = _quantity;
        window.OpenAdvanced(new FormBag
        {
            Kind = _kind,
            Keys = _keys,
            Values = shown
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

    private void WriteFields()
    {
        foreach (var pair in _editors)
        {
            if (pair.Value.Visibility != Visibility.Visible)
                continue;

            if (string.Equals(pair.Key, AppCatalog.ScaffoldTakeoff, StringComparison.Ordinal))
                continue;

            if (BoolField.Owns(pair.Value))
                Write(pair.Key, BoolField.Read(pair.Value));
            else if (pair.Value is TextBox text)
                Write(pair.Key, text.Text ?? "");
        }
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
