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
        _keys = keys;
        _values = values;
        _quantity = quantity;
        _kind = kind;
        _shown = owner is MainWindow window ? window.FormSurface(keys) : Array.Empty<PropertyKey>();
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
        if (_keys.Count == 0)
        {
            Refusal.Text = refusal.Length == 0 ? "PropertyKey is missing." : refusal;
            OkButton.IsEnabled = false;
            return;
        }

        Arrange(true);
    }

    internal void ApplySurface()
    {
        if (_keys.Count == 0 || Owner is not MainWindow window)
            return;

        _shown = window.FormSurface(_keys);
        Arrange(false);
    }

    private void Arrange(bool load)
    {
        CollapseSeeds();
        foreach (var caption in _captions.Values)
            caption.Visibility = Visibility.Collapsed;

        foreach (var editor in _editors.Values)
            editor.Visibility = Visibility.Collapsed;

        var need = _shown.Count + 2;
        while (Fields.RowDefinitions.Count < need)
            Fields.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var row = 0;
        foreach (var key in _shown)
        {
            Place(key, row, load);
            row++;
        }

        Grid.SetRow(Refusal, row);
        Grid.SetRow(Commands, row + 1);
        Height = 320 + Math.Max(0, _shown.Count - 5) * 32;
    }

    private void CollapseSeeds()
    {
        NameCaption.Visibility = Visibility.Collapsed;
        NameBox.Visibility = Visibility.Collapsed;
        ColorCaption.Visibility = Visibility.Collapsed;
        ColorBox.Visibility = Visibility.Collapsed;
        TakeoffCaption.Visibility = Visibility.Collapsed;
        TakeoffBox.Visibility = Visibility.Collapsed;
        IncludeCaption.Visibility = Visibility.Collapsed;
        IncludeBox.Visibility = Visibility.Collapsed;
        AlternateCaption.Visibility = Visibility.Collapsed;
        AlternateBox.Visibility = Visibility.Collapsed;
    }

    private void Place(PropertyKey key, int row, bool load)
    {
        if (string.Equals(key.Key, AppCatalog.ScaffoldName, StringComparison.Ordinal))
        {
            NameCaption.Text = key.Label;
            if (load)
                NameBox.Text = Read(key.Key);

            NameCaption.Visibility = Visibility.Visible;
            NameBox.Visibility = Visibility.Visible;
            Grid.SetRow(NameCaption, row);
            Grid.SetRow(NameBox, row);
            return;
        }

        if (string.Equals(key.Key, AppCatalog.ScaffoldColor, StringComparison.Ordinal))
        {
            ColorCaption.Text = key.Label;
            if (load)
                ColorBox.Text = Read(key.Key);

            ColorCaption.Visibility = Visibility.Visible;
            ColorBox.Visibility = Visibility.Visible;
            Grid.SetRow(ColorCaption, row);
            Grid.SetRow(ColorBox, row);
            return;
        }

        if (string.Equals(key.Key, AppCatalog.ScaffoldTakeoff, StringComparison.Ordinal))
        {
            TakeoffCaption.Text = key.Label;
            if (load)
                TakeoffBox.Text = _quantity;

            TakeoffCaption.Visibility = Visibility.Visible;
            TakeoffBox.Visibility = Visibility.Visible;
            Grid.SetRow(TakeoffCaption, row);
            Grid.SetRow(TakeoffBox, row);
            return;
        }

        if (string.Equals(key.Key, AppCatalog.ScaffoldIncludeOnProposal, StringComparison.Ordinal))
        {
            IncludeCaption.Text = key.Label;
            if (load)
                IncludeBox.IsChecked = Checked(key.Key);

            IncludeCaption.Visibility = Visibility.Visible;
            IncludeBox.Visibility = Visibility.Visible;
            Grid.SetRow(IncludeCaption, row);
            Grid.SetRow(IncludeBox, row);
            return;
        }

        if (string.Equals(key.Key, AppCatalog.ScaffoldIsAlternate, StringComparison.Ordinal))
        {
            AlternateCaption.Text = key.Label;
            if (load)
                AlternateBox.IsChecked = Checked(key.Key);

            AlternateCaption.Visibility = Visibility.Visible;
            AlternateBox.Visibility = Visibility.Visible;
            Grid.SetRow(AlternateCaption, row);
            Grid.SetRow(AlternateBox, row);
            return;
        }

        var caption = CaptionFor(key);
        var editor = EditorFor(key);
        caption.Visibility = Visibility.Visible;
        editor.Visibility = Visibility.Visible;
        Grid.SetRow(caption, row);
        Grid.SetRow(editor, row);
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
        Grid.SetColumn(caption, 0);
        Fields.Children.Add(caption);
        _captions[key.Key] = caption;
        return caption;
    }

    private Control EditorFor(PropertyKey key)
    {
        if (_editors.TryGetValue(key.Key, out var editor))
            return editor;

        if (string.Equals(key.ValueType, "bool", StringComparison.OrdinalIgnoreCase))
        {
            editor = new CheckBox
            {
                Margin = new Thickness(0, 4, 0, 4),
                VerticalAlignment = VerticalAlignment.Center,
                IsChecked = Checked(key.Key)
            };
        }
        else
        {
            var box = new TextBox
            {
                Margin = new Thickness(0, 4, 0, 4),
                Text = Read(key.Key)
            };
            if (string.Equals(key.ValueType, "color", StringComparison.OrdinalIgnoreCase))
            {
                box.IsReadOnly = true;
                box.PreviewMouseLeftButtonDown += CustomColorClick;
            }

            editor = box;
        }

        Grid.SetColumn(editor, 1);
        Fields.Children.Add(editor);
        _editors[key.Key] = editor;
        return editor;
    }

    private void CustomColorClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (sender is not TextBox box)
            return;

        if (!ColorDialog.TryPick(this, box.Text, out var hex))
            return;

        box.Text = hex;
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
        if (NameBox.Visibility == Visibility.Visible)
            Write(AppCatalog.ScaffoldName, NameBox.Text ?? "");

        if (ColorBox.Visibility == Visibility.Visible)
            Write(AppCatalog.ScaffoldColor, ColorBox.Text ?? "");

        if (IncludeBox.Visibility == Visibility.Visible)
            Write(AppCatalog.ScaffoldIncludeOnProposal, IncludeBox.IsChecked == true ? "1" : "0");

        if (AlternateBox.Visibility == Visibility.Visible)
            Write(AppCatalog.ScaffoldIsAlternate, AlternateBox.IsChecked == true ? "1" : "0");

        foreach (var pair in _editors)
        {
            if (pair.Value.Visibility != Visibility.Visible)
                continue;

            if (pair.Value is CheckBox check)
                Write(pair.Key, check.IsChecked == true ? "1" : "0");
            else if (pair.Value is TextBox text)
                Write(pair.Key, text.Text ?? "");
        }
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
