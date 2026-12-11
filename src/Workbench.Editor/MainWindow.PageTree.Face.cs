using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    internal const double PageFaceButton = 16;

    internal const double PageFaceGap = 8;

    private readonly Dictionary<PageTreeNode, ToggleButton> _pageVisible = new();

    private void PlacePageVisible(Border row)
    {
        if (row.DataContext is not PageTreeNode node
            || node.Kind != PageTreeKind.Page
            || node.Id.Length == 0)
            return;

        var right = SlotTreeView.NamedChild<StackPanel>(row, "NodeRight");
        var label = SlotTreeView.NamedChild<TextBlock>(row, "NodeLabel");
        if (right is null || label?.Parent is not Grid nameCell)
            return;

        EnsurePageSheet(nameCell);
        var face = EnsurePageFace(right);
        var toggle = EnsurePageVisible(face);
        EnsurePageScale(face);
        toggle.Tag = node;
        _pageVisible[node] = toggle;
        ShowPageVisible(node, toggle);
    }

    private static void EnsurePageSheet(Grid nameCell)
    {
        foreach (var child in nameCell.Children)
        {
            if (child is Image image && image.Name == "PageSheet")
                return;
        }

        nameCell.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        nameCell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        foreach (UIElement child in nameCell.Children)
            Grid.SetColumn(child, 1);

        var badge = ListRowFormat.Icon("PageSheet16.png");
        badge.Name = "PageSheet";
        badge.Margin = new Thickness(0, 0, 4, 0);
        badge.HorizontalAlignment = HorizontalAlignment.Left;
        badge.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(badge, 0);
        nameCell.Children.Add(badge);
    }

    private static Grid EnsurePageFace(StackPanel right)
    {
        foreach (var child in right.Children)
        {
            if (child is Grid face && face.Name == "PageFace")
                return face;
        }

        var grid = new Grid
        {
            Name = "PageFace",
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        grid.ColumnDefinitions.Add(new ColumnDefinition
        {
            Width = new GridLength(PageFaceGap + PageFaceButton)
        });
        grid.ColumnDefinitions.Add(new ColumnDefinition
        {
            Width = new GridLength(PageFaceGap + PageFaceButton)
        });
        right.Children.Add(grid);
        return grid;
    }

    private ToggleButton EnsurePageVisible(Grid face)
    {
        foreach (var child in face.Children)
        {
            if (child is ToggleButton button && button.Name == "PageVisible")
                return button;
        }

        var toggle = PageFaceToggle("PageVisible");
        toggle.HorizontalAlignment = HorizontalAlignment.Center;
        toggle.VerticalAlignment = VerticalAlignment.Center;
        toggle.PreviewMouseLeftButtonDown += PageVisibleDown;
        toggle.Click += PageVisibleClick;
        Grid.SetColumn(toggle, 0);
        face.Children.Add(toggle);
        return toggle;
    }

    private static Image EnsurePageScale(Grid face)
    {
        foreach (var child in face.Children)
        {
            if (child is Image scale && scale.Name == "PageScale")
                return scale;
        }

        var badge = ListRowFormat.Icon("Scaled16.png");
        badge.Name = "PageScale";
        badge.Margin = new Thickness(0);
        badge.HorizontalAlignment = HorizontalAlignment.Center;
        badge.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(badge, 1);
        face.Children.Add(badge);
        return badge;
    }

    private static ToggleButton PageFaceToggle(string name)
    {
        return new ToggleButton
        {
            Name = name,
            Width = PageFaceButton,
            Height = PageFaceButton,
            MinWidth = 0,
            MinHeight = 0,
            Margin = new Thickness(0),
            Style = ListRowFormat.IconToggle,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    private void PageVisibleDown(object sender, MouseButtonEventArgs e)
    {
        PageTree.ClearPress();
        if (sender is not ToggleButton toggle || toggle.Tag is not PageTreeNode page)
            return;

        var shownId = LastPage.ShownPage(ShownTabPageId());
        if (shownId.Length == 0 || string.Equals(page.Id, shownId, StringComparison.Ordinal))
            return;

        if (PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            return;

        var shown = FindPage(roots, shownId);
        if (shown is null)
            return;

        SelectOnly(shown);
    }

    private void PageVisibleClick(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton toggle || toggle.Tag is not PageTreeNode page)
            return;

        e.Handled = true;
        if (page.Kind != PageTreeKind.Page || page.Id.Length == 0 || PageTree.Editing is not null)
        {
            ShowPageVisible(page, toggle);
            return;
        }

        var visible = !AnyPageChildVisible(page);
        string? failed = null;
        while (true)
        {
            try
            {
                failed = SavePageInstances(page.Id, visible);
                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return;
            }
            catch (Exception error)
            {
                failed = error.Message;
                break;
            }
        }

        if (failed is null)
        {
            while (true)
            {
                try
                {
                    failed = SavePageOverlays(page.Id, visible);
                    break;
                }
                catch (Exception error) when (ExternalFault.Is(error))
                {
                    if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                        continue;

                    return;
                }
                catch (Exception error)
                {
                    failed = error.Message;
                    break;
                }
            }
        }

        ApplyPageChildren(page.Id);
        if (failed is null)
            return;

        MessageBox.Show(this, failed, "Page", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void ApplyPageChildren(string pageId)
    {
        ApplyPageInstances(pageId);
        ApplyPageOverlays(pageId);
        ShowPageVisibleButtons();
    }

    private void ShowPageVisibleButtons()
    {
        if (PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            return;

        ShowPageVisibleButtons(roots);
    }

    private void ShowPageVisibleButtons(IEnumerable<PageTreeNode> nodes)
    {
        foreach (var node in nodes)
        {
            if (node.Kind == PageTreeKind.Page && _pageVisible.TryGetValue(node, out var toggle))
                ShowPageVisible(node, toggle);

            if (node.Children.Count > 0)
                ShowPageVisibleButtons(node.Children);
        }
    }

    internal void ShowPageVisible(string pageId)
    {
        if (pageId.Length == 0 || PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            return;

        var page = FindPage(roots, pageId);
        if (page is null || page.Kind != PageTreeKind.Page || !_pageVisible.TryGetValue(page, out var toggle))
            return;

        ShowPageVisible(page, toggle);
    }

    private void ShowPageVisible(PageTreeNode page, ToggleButton toggle)
    {
        var shown = PageChildrenShown(page);
        if (toggle.IsChecked != shown)
            toggle.IsChecked = shown;

        ApplyPageFace(toggle, shown ? "Page_Visibility16.png" : "Converted16_Off.png");

        var show = page.Children.Count > 0;
        var visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (toggle.Visibility != visibility)
            toggle.Visibility = visibility;

        if (toggle.Parent is not Panel panel)
            return;

        foreach (var child in panel.Children)
        {
            if (child is Image scale && scale.Name == "PageScale")
                ShowPageScale(page, scale);
        }
    }

    private void ShowPageScale(PageTreeNode page, Image scale)
    {
        var visibility = PageRowScaled(page.Id) ? Visibility.Visible : Visibility.Collapsed;
        if (scale.Visibility != visibility)
            scale.Visibility = visibility;
    }

    private bool PageRowScaled(string pageId)
    {
        while (true)
        {
            try
            {
                return new PageStore().TryScaleFor(_openFolder, pageId, out _, out _);
            }
            catch (Exception error) when ((error is InvalidOperationException
                or IOException
                or ArgumentException
                or DbException) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return false;
            }
            catch (Exception error) when (error is InvalidOperationException
                or IOException
                or ArgumentException
                or DbException)
            {
                return false;
            }
        }
    }

    private static void ApplyPageFace(ToggleButton toggle, string file)
    {
        if (toggle.Content is Image image)
            ListRowFormat.UseIcon(image, file);
        else
            toggle.Content = ListRowFormat.Icon(file);
    }

    private bool AnyPageChildVisible(PageTreeNode page)
    {
        foreach (var pair in _overlayNodes)
        {
            if (!ReferenceEquals(pair.Key.Parent, page))
                continue;

            if (pair.Value.Visible)
                return true;
        }

        foreach (var pair in _instanceNodes)
        {
            if (!string.Equals(pair.Value.PageId, page.Id, StringComparison.Ordinal))
                continue;

            if (pair.Value.Instance is not GeometryInstance instance || !OnInstancePage(instance, page.Id))
                continue;

            if (pair.Value.Visible)
                return true;
        }

        return false;
    }

    private bool PageChildrenShown(PageTreeNode page)
    {
        foreach (var pair in _overlayNodes)
        {
            if (!ReferenceEquals(pair.Key.Parent, page))
                continue;

            if (!pair.Value.Visible)
                return false;
        }

        foreach (var pair in _instanceNodes)
        {
            if (!string.Equals(pair.Value.PageId, page.Id, StringComparison.Ordinal))
                continue;

            if (pair.Value.Instance is not GeometryInstance instance || !OnInstancePage(instance, page.Id))
                continue;

            if (!pair.Value.Visible)
                return false;
        }

        return true;
    }
}
