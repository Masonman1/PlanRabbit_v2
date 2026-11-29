using System.Globalization;
using System.Windows;
using Workbench.Data;

namespace Workbench.Editor;

public partial class BlankPage : Window
{
    private static readonly ScalePreset[] Presets =
    {
        Preset(ScalePresets.Architectural, "1/8\" = 1' 0\""),
        Preset(ScalePresets.Engineer, "1\" = 10'"),
        Preset(ScalePresets.Ratio, "1:100")
    };

    public BlankPage()
    {
        InitializeComponent();
        PresetBox.ItemsSource = Presets;
        PresetBox.SelectedIndex = -1;
    }

    public string PageName { get; private set; } = "New Page";

    public double WidthInches { get; private set; } = 36;

    public double HeightInches { get; private set; } = 24;

    public Ingest.BlankScale? Scale { get; private set; }

    private void AcceptClick(object sender, RoutedEventArgs e)
    {
        if (!TryInches(WidthBox.Text, out var width) || !TryInches(HeightBox.Text, out var height))
        {
            Refusal.Text = "Width and height must be finite and greater than zero.";
            return;
        }

        var name = NameBox.Text ?? "";
        Ingest.BlankScale? scale = null;
        if (PresetBox.SelectedItem is ScalePreset preset)
            scale = new Ingest.BlankScale(preset.FeetPerPaperInch, preset.Caption);

        PageName = string.IsNullOrWhiteSpace(name) ? "New Page" : name.Trim();
        WidthInches = width;
        HeightInches = height;
        Scale = scale;
        DialogResult = true;
    }

    private static bool TryInches(string? text, out double inches)
    {
        return double.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out inches)
            && double.IsFinite(inches)
            && inches > 0;
    }

    private static ScalePreset Preset(IReadOnlyList<ScalePreset> presets, string label)
    {
        foreach (var preset in presets)
        {
            if (string.Equals(preset.Label, label, StringComparison.Ordinal))
                return preset;
        }

        throw new InvalidOperationException("Scale preset is missing.");
    }
}
