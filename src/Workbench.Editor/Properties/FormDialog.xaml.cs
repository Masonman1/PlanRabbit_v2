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
    public FormBagKind? Kind { get; init; }

    public IReadOnlyList<PropertyKey> Keys { get; init; } = Array.Empty<PropertyKey>();

    public IReadOnlyDictionary<string, string> Values { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);
}

public partial class FormDialog : Window
{
    private readonly IReadOnlyList<PropertyKey> _keys;

    private readonly IDictionary<string, string> _values;

    private readonly string _quantity;

    private readonly FormBagKind _kind;

    private FormDialog(
        IReadOnlyList<PropertyKey> keys,
        IDictionary<string, string> values,
        string refusal,
        string quantity,
        FormBagKind kind)
    {
        InitializeComponent();
        _keys = keys;
        _values = values;
        _quantity = quantity;
        _kind = kind;
        LoadFields(refusal);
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
            kind);
        if (owner.IsVisible)
        {
            dialog.Owner = owner;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        return dialog.ShowDialog() == true;
    }

    private void LoadFields(string refusal)
    {
        if (_keys.Count == 0)
        {
            Refusal.Text = refusal.Length == 0 ? "PropertyKey is missing." : refusal;
            OkButton.IsEnabled = false;
            return;
        }

        var row = 0;
        foreach (var key in _keys)
        {
            Place(key, row);
            row++;
        }
    }

    private void Place(PropertyKey key, int row)
    {
        if (string.Equals(key.Key, AppCatalog.ScaffoldName, StringComparison.Ordinal))
        {
            NameCaption.Text = key.Label;
            NameBox.Text = Read(key.Key);
            Grid.SetRow(NameCaption, row);
            Grid.SetRow(NameBox, row);
            return;
        }

        if (string.Equals(key.Key, AppCatalog.ScaffoldColor, StringComparison.Ordinal))
        {
            ColorCaption.Text = key.Label;
            ColorBox.Text = Read(key.Key);
            Grid.SetRow(ColorCaption, row);
            Grid.SetRow(ColorBox, row);
            return;
        }

        if (string.Equals(key.Key, AppCatalog.ScaffoldTakeoff, StringComparison.Ordinal))
        {
            TakeoffCaption.Text = key.Label;
            TakeoffBox.Text = _quantity;
            Grid.SetRow(TakeoffCaption, row);
            Grid.SetRow(TakeoffBox, row);
            return;
        }

        if (string.Equals(key.Key, AppCatalog.ScaffoldIncludeOnProposal, StringComparison.Ordinal))
        {
            IncludeCaption.Text = key.Label;
            IncludeBox.IsChecked = Checked(key.Key);
            Grid.SetRow(IncludeCaption, row);
            Grid.SetRow(IncludeBox, row);
            return;
        }

        if (string.Equals(key.Key, AppCatalog.ScaffoldIsAlternate, StringComparison.Ordinal))
        {
            AlternateCaption.Text = key.Label;
            AlternateBox.IsChecked = Checked(key.Key);
            Grid.SetRow(AlternateCaption, row);
            Grid.SetRow(AlternateBox, row);
        }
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
        Write(AppCatalog.ScaffoldName, NameBox.Text ?? "");
        Write(AppCatalog.ScaffoldColor, ColorBox.Text ?? "");
        Write(AppCatalog.ScaffoldIncludeOnProposal, IncludeBox.IsChecked == true ? "1" : "0");
        Write(AppCatalog.ScaffoldIsAlternate, AlternateBox.IsChecked == true ? "1" : "0");
    }

    private void ColorClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (!ColorDialog.TryPick(this, ColorBox.Text, out var hex))
            return;

        ColorBox.Text = hex;
    }

    private string Read(string key)
    {
        return _values.TryGetValue(key, out var value) ? value : "";
    }

    private bool Checked(string key)
    {
        var value = Read(key);
        return string.Equals(value, "1", StringComparison.Ordinal)
            || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
    }

    private void Write(string key, string value)
    {
        if (_keys.Any(row => string.Equals(row.Key, key, StringComparison.Ordinal)))
            _values[key] = value;
    }

    private const int HwndParent = -8;

    private const uint SwpNoMove = 0x0002;

    private const uint SwpNoSize = 0x0001;

    private const uint SwpNoActivate = 0x0010;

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
