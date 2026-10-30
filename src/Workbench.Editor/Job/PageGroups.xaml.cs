using System.Windows;
using System.Windows.Controls;
using Workbench.Data;

namespace Workbench.Editor;

public sealed class PageGroupNode
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    public string ParentId { get; set; } = "";

    public List<PageGroupNode> Children { get; } = new();
}

public partial class PageGroups : Window
{
    private readonly List<ParentChoice> _parents = new();

    private string _selectedId = "";

    private bool _loading;

    public PageGroups()
    {
        InitializeComponent();
        try
        {
            Reload();
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        RestoreSelection();
    }

    private void GroupSelected(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (_loading || e.NewValue is not PageGroupNode node)
            return;

        _selectedId = node.Id;
        NameBox.Text = node.Name;
        SelectParent(node.ParentId);
        Refusal.Text = "";
    }

    private void AddClick(object sender, RoutedEventArgs e)
    {
        Refusal.Text = "";
        try
        {
            _selectedId = new PageGroup().Add(NameBox.Text, ChosenParent());
            Reload();
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
        }
    }

    private void SaveClick(object sender, RoutedEventArgs e)
    {
        Refusal.Text = "";
        if (_selectedId.Length == 0)
        {
            Refusal.Text = "A group is required.";
            return;
        }

        try
        {
            new PageGroup().Save(_selectedId, NameBox.Text, ChosenParent());
            Reload();
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
        }
    }

    private void MoveClick(object sender, RoutedEventArgs e)
    {
        Refusal.Text = "";
        if (PageGrid.SelectedItem is not PageGroupPageRow page)
        {
            Refusal.Text = "A page is required.";
            return;
        }

        if (_selectedId.Length == 0)
        {
            Refusal.Text = "A group is required.";
            return;
        }

        try
        {
            new PageGroup().MovePage(page.PageId, _selectedId);
            Reload();
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
        }
    }

    private void DeleteClick(object sender, RoutedEventArgs e)
    {
        Refusal.Text = "";
        if (_selectedId.Length == 0)
        {
            Refusal.Text = "A group is required.";
            return;
        }

        try
        {
            new PageGroup().Delete(_selectedId);
            _selectedId = "";
            NameBox.Text = "";
            Reload();
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
        }
    }

    private void Reload()
    {
        var selectedPage = PageGrid.SelectedItem is PageGroupPageRow page ? page.PageId : "";
        var groups = new PageGroup().List();
        var pages = new PageGroup().Pages();
        _loading = true;
        try
        {
            BindParents(groups);
            BindTree(groups);
            PageGrid.ItemsSource = pages;
            if (selectedPage.Length > 0)
            {
                foreach (var row in pages)
                {
                    if (row.PageId != selectedPage)
                        continue;

                    PageGrid.SelectedItem = row;
                    break;
                }
            }

            var selected = Find(groups, _selectedId);
            if (selected is null)
            {
                _selectedId = "";
                SelectParent("");
            }
            else
            {
                NameBox.Text = selected.Name;
                SelectParent(selected.ParentId);
            }
        }
        finally
        {
            _loading = false;
        }

        if (IsLoaded)
            RestoreSelection();
    }

    private void BindParents(IReadOnlyList<PageGroupRow> groups)
    {
        _parents.Clear();
        _parents.Add(new ParentChoice { Id = "", Name = "None" });
        foreach (var group in groups)
        {
            _parents.Add(new ParentChoice
            {
                Id = group.Id,
                Name = group.Name
            });
        }

        ParentBox.ItemsSource = null;
        ParentBox.ItemsSource = _parents;
        ParentBox.SelectedIndex = 0;
    }

    private void BindTree(IReadOnlyList<PageGroupRow> groups)
    {
        var nodes = new Dictionary<string, PageGroupNode>();
        foreach (var group in groups)
        {
            nodes[group.Id] = new PageGroupNode
            {
                Id = group.Id,
                Name = group.Name,
                ParentId = group.ParentId
            };
        }

        var roots = new List<PageGroupNode>();
        foreach (var group in groups)
        {
            var node = nodes[group.Id];
            if (group.ParentId.Length > 0
                && group.ParentId != group.Id
                && nodes.TryGetValue(group.ParentId, out var parent))
            {
                parent.Children.Add(node);
            }
            else
            {
                roots.Add(node);
            }
        }

        GroupTree.ItemsSource = roots;
    }

    private void RestoreSelection()
    {
        if (_selectedId.Length == 0)
            return;

        _loading = true;
        try
        {
            GroupTree.UpdateLayout();
            SelectNode(GroupTree, _selectedId);
        }
        finally
        {
            _loading = false;
        }
    }

    private static bool SelectNode(ItemsControl parent, string id)
    {
        foreach (var item in parent.Items)
        {
            if (parent.ItemContainerGenerator.ContainerFromItem(item) is not TreeViewItem container)
                continue;

            if (item is PageGroupNode node && node.Id == id)
            {
                container.IsSelected = true;
                return true;
            }

            container.IsExpanded = true;
            container.UpdateLayout();
            if (SelectNode(container, id))
                return true;
        }

        return false;
    }

    private void SelectParent(string parentId)
    {
        foreach (var choice in _parents)
        {
            if (choice.Id != parentId)
                continue;

            ParentBox.SelectedItem = choice;
            return;
        }

        ParentBox.SelectedIndex = _parents.Count == 0 ? -1 : 0;
    }

    private string ChosenParent()
    {
        return ParentBox.SelectedItem is ParentChoice choice ? choice.Id : "";
    }

    private static PageGroupRow? Find(IReadOnlyList<PageGroupRow> groups, string id)
    {
        if (id.Length == 0)
            return null;

        foreach (var group in groups)
        {
            if (group.Id == id)
                return group;
        }

        return null;
    }

    private sealed class ParentChoice
    {
        public string Id { get; set; } = "";

        public string Name { get; set; } = "";
    }
}
