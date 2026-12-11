using System.Windows;
using System.Windows.Controls;
using Workbench.Data;

namespace Workbench.Editor;

public partial class OverlayPick : Window
{
    private readonly string _hostPageId;

    private string _sourcePageId = "";

    private string _color = "";

    public OverlayPick(string folder, string hostPageId)
    {
        _hostPageId = hostPageId ?? "";
        InitializeComponent();
        LoadChoices(folder ?? "");
    }

    public string SourcePageId => _sourcePageId;

    public string ColorHex => _color;

    public static bool TryShow(Window owner, string folder, string hostPageId, out string sourcePageId, out string color)
    {
        sourcePageId = "";
        color = "";
        if (string.IsNullOrEmpty(hostPageId))
            return false;

        var dialog = new OverlayPick(folder, hostPageId);
        dialog.Owner = owner;
        if (dialog.ShowDialog() != true)
            return false;

        sourcePageId = dialog.SourcePageId;
        color = dialog.ColorHex;
        return sourcePageId.Length > 0 && color.Length > 0;
    }

    private void LoadChoices(string folder)
    {
        ColorList.Items.Add(new ColorChoice("Red", "#C00000"));
        ColorList.Items.Add(new ColorChoice("Green", "#0A7A0A"));
        ColorList.Items.Add(new ColorChoice("Blue", "#0047AB"));
        ColorList.Items.Add(new ColorChoice("Orange", "#D45500"));
        ColorList.Items.Add(new ColorChoice("Magenta", "#A000A0"));
        ColorList.Items.Add(new ColorChoice("Cyan", "#007A8A"));
        ColorList.SelectedIndex = 0;

        while (true)
        {
            try
            {
                foreach (var page in new PageStore().ListFor(folder))
                {
                    if (page.Id.Length == 0 || string.Equals(page.Id, _hostPageId, StringComparison.Ordinal))
                        continue;

                    var title = page.Title.Trim();
                    PageList.Items.Add(new PageChoice(page.Id, title.Length == 0 ? page.Id : title));
                }

                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                PageList.Items.Clear();
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                break;
            }
            catch (Exception error)
            {
                Refusal.Text = error.Message;
                break;
            }
        }

        if (PageList.Items.Count == 0 && Refusal.Text.Length == 0)
            Refusal.Text = "There is no other page.";
    }

    private void PagePicked(object sender, SelectionChangedEventArgs e)
    {
        OkButton.IsEnabled = PageList.SelectedItem is PageChoice && ColorList.SelectedItem is ColorChoice;
    }

    private void AcceptClick(object sender, RoutedEventArgs e)
    {
        if (PageList.SelectedItem is not PageChoice page || ColorList.SelectedItem is not ColorChoice color)
            return;

        _sourcePageId = page.Id;
        _color = color.Hex;
        DialogResult = true;
    }

    private sealed class PageChoice(string id, string title)
    {
        public string Id { get; } = id;

        public string Title { get; } = title;
    }

    private sealed class ColorChoice(string name, string hex)
    {
        public string Name { get; } = name;

        public string Hex { get; } = hex;
    }
}
