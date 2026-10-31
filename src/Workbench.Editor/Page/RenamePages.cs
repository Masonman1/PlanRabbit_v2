using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Workbench.Data;

namespace Workbench.Editor;

public static class RenamePages
{
    public static bool IsOpen { get; private set; }

    public static void Run(Window owner, SheetView sheet)
    {
        if (!OpenJob.IsOpen || owner is null || sheet is null || IsOpen)
            return;

        IReadOnlyList<PageRenameRow> pages;
        try
        {
            pages = new PageStore().List();
        }
        catch (Exception error)
        {
            MessageBox.Show(owner, error.Message, "Rename Pages", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (pages.Count == 0)
        {
            MessageBox.Show(owner, "A page is required.", "Rename Pages", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        IsOpen = true;
        try
        {
            var walk = new Walk(owner, sheet, pages);
            walk.ShowDialog();
        }
        finally
        {
            IsOpen = false;
            sheet.FitSheet();
        }
    }

    private sealed class Walk : Window
    {
        private readonly SheetView _sheet;

        private readonly List<PageRenameRow> _pages;

        private readonly TextBox _title = new();

        private readonly TextBlock _refusal = new();

        private int _index;

        public Walk(Window owner, SheetView sheet, IReadOnlyList<PageRenameRow> pages)
        {
            _sheet = sheet;
            _pages = pages.ToList();
            Owner = owner;
            Title = "Rename Pages";
            Width = 440;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.Manual;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Content = Body();
            Loaded += (_, _) => ShowPage();
            ContentRendered += (_, _) => Place();
            PreviewKeyDown += OnPreviewKeyDown;
            Place();
        }

        private UIElement Body()
        {
            var panel = new StackPanel();
            _title.Margin = new Thickness(12, 12, 12, 4);
            _refusal.Margin = new Thickness(12, 0, 12, 4);
            _refusal.TextWrapping = TextWrapping.Wrap;
            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(12, 0, 12, 12)
            };
            var prev = new Button
            {
                Content = "Save and Prev",
                Margin = new Thickness(0, 0, 8, 0)
            };
            prev.Click += (_, _) => SaveAndPrev();
            var next = new Button { Content = "Save and Next" };
            next.Click += (_, _) => SaveAndNext();
            buttons.Children.Add(prev);
            buttons.Children.Add(next);
            panel.Children.Add(_title);
            panel.Children.Add(_refusal);
            panel.Children.Add(buttons);
            return panel;
        }

        private void Place()
        {
            var source = PresentationSource.FromVisual(_sheet);
            if (source?.CompositionTarget is null)
                return;

            var corner = source.CompositionTarget.TransformFromDevice.Transform(
                _sheet.PointToScreen(new Point(0, 0)));
            Left = corner.X;
            Top = corner.Y;
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter)
                return;

            e.Handled = true;
            SaveAndNext();
        }

        private void SaveAndNext()
        {
            if (!SaveTitle())
                return;

            if (_index + 1 >= _pages.Count)
            {
                Close();
                return;
            }

            _index++;
            ShowPage();
        }

        private void SaveAndPrev()
        {
            if (!SaveTitle())
                return;

            if (_index > 0)
                _index--;

            ShowPage();
        }

        private bool SaveTitle()
        {
            var text = _title.Text ?? "";
            if (string.IsNullOrWhiteSpace(text))
            {
                _refusal.Text = "Blank title is refused.";
                return false;
            }

            try
            {
                _pages[_index] = new PageStore().Rename(_pages[_index].Id, text);
            }
            catch (Exception error)
            {
                _refusal.Text = error.Message;
                return false;
            }

            if (Owner is MainWindow window)
                window.ShowRenamedTitle(_pages[_index]);

            return true;
        }

        private void ShowPage()
        {
            var page = _pages[_index];
            _title.Text = page.Title ?? "";
            _refusal.Text = "";
            _title.SelectAll();
            _title.Focus();
            var fullPath = Full(page.FilePath);
            _sheet.FrameTitleBand(page.Id, fullPath, page.PixelWidth, page.PixelHeight);
            _sheet.Prefetch(Neighbors());
        }

        private List<TitleNeighbor> Neighbors()
        {
            var neighbors = new List<TitleNeighbor>();
            if (_index > 0)
                neighbors.Add(Neighbor(_pages[_index - 1]));

            if (_index + 1 < _pages.Count)
                neighbors.Add(Neighbor(_pages[_index + 1]));

            return neighbors;
        }

        private static TitleNeighbor Neighbor(PageRenameRow page)
        {
            return new TitleNeighbor(page.Id, Full(page.FilePath));
        }

        private static string Full(string? filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                return "";

            var folder = JobStore.OpenFolder;
            if (string.IsNullOrWhiteSpace(folder))
                return "";

            try
            {
                return Path.IsPathRooted(filePath)
                    ? Path.GetFullPath(filePath)
                    : Path.GetFullPath(Path.Combine(folder, filePath));
            }
            catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException or IOException)
            {
                return "";
            }
        }
    }
}
