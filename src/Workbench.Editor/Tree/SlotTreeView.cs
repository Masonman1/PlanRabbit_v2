using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Workbench.Editor;

public partial class SlotTreeView : TreeView
{
    private readonly HashSet<Border> _hooked = new();

    public SlotTreeView()
    {
        InitializeComponent();
        PreviewMouseMove += DragStart;
        Loaded += PaintBrushes;
    }

    public event EventHandler<SlotRowArgs>? RowReady;

    public event EventHandler<SlotNodeArgs>? ExpandNode;

    public static T? NamedChild<T>(DependencyObject parent, string name) where T : FrameworkElement
    {
        if (parent is T element && element.Name == name)
            return element;

        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < count; i++)
        {
            var found = NamedChild<T>(VisualTreeHelper.GetChild(parent, i), name);
            if (found is not null)
                return found;
        }

        return null;
    }

    public TreeViewItem? ContainerOf(SlotNode target)
    {
        return ContainerOf(this, target);
    }

    public TreeViewItem? HitItem(DependencyObject? start)
    {
        var current = start;
        while (current is not null)
        {
            if (current is TreeViewItem item)
                return item;

            current = NextVisual(current);
        }

        return null;
    }

    public static void OpenRowMenu(ContextMenu menu)
    {
        menu.IsOpen = true;
    }

    private void PaintBrushes(object sender, RoutedEventArgs e)
    {
        Resources[SystemColors.HighlightBrushKey] = new SolidColorBrush(Colors.Transparent);
        Resources[SystemColors.InactiveSelectionHighlightBrushKey] = new SolidColorBrush(Colors.Transparent);
        Resources[SystemColors.HighlightTextBrushKey] = new SolidColorBrush(SystemColors.ControlTextColor);
        Resources[SystemColors.InactiveSelectionHighlightTextBrushKey] = new SolidColorBrush(SystemColors.ControlTextColor);
    }

    private void RowLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Border row)
            return;

        if (_hooked.Add(row))
            row.DataContextChanged += RowContext;

        PrepareRow(row);
    }

    private void RowContext(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is Border row)
            PrepareRow(row);
    }

    private void PrepareRow(Border row)
    {
        RowReady?.Invoke(this, new SlotRowArgs(row));
        WatchRow(row);
    }

    private void Remove(SlotNode node)
    {
        if (node.ParentItem is SlotNode parent)
            parent.ChildItems.Remove(node);
        else
            Roots()?.Remove(node);

        node.ParentItem = null;
    }

    private IList? Roots()
    {
        if (ItemsSource is IList list)
            return list;

        if (ItemsSource is not null)
            return null;

        return Items;
    }

    private static int FolderIndex(IList siblings)
    {
        var index = 0;
        while (index < siblings.Count && siblings[index] is SlotNode node && node.IsFolder)
            index++;

        return index;
    }

    private static DependencyObject? NextVisual(DependencyObject current)
    {
        if (current is Visual)
            return VisualTreeHelper.GetParent(current);

        return LogicalTreeHelper.GetParent(current);
    }

    private static TreeViewItem? ContainerOf(ItemsControl parent, SlotNode target)
    {
        foreach (var item in parent.Items)
        {
            if (parent.ItemContainerGenerator.ContainerFromItem(item) is not TreeViewItem container)
                continue;

            if (ReferenceEquals(item, target))
                return container;

            var nested = ContainerOf(container, target);
            if (nested is not null)
                return nested;
        }

        return null;
    }
}

public abstract class SlotNode : INotifyPropertyChanged
{
    private string _name = "";

    private string _editText = "";

    private bool _isEditing;

    private bool _isSelected;

    private bool _searchShown = true;

    public event PropertyChangedEventHandler? PropertyChanged;

    public abstract bool IsFolder { get; }

    public abstract IList ChildItems { get; }

    public abstract SlotNode? ParentItem { get; set; }

    public bool IsPending { get; set; }

    public string Id { get; set; } = "";

    public object? Tag { get; set; }

    public string Name
    {
        get => _name;
        set
        {
            if (_name == value)
                return;

            _name = value;
            Changed(nameof(Name));
        }
    }

    public string EditText
    {
        get => _editText;
        set
        {
            if (_editText == value)
                return;

            _editText = value;
            Changed(nameof(EditText));
        }
    }

    public bool IsEditing
    {
        get => _isEditing;
        set
        {
            if (_isEditing == value)
                return;

            _isEditing = value;
            Changed(nameof(IsEditing));
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
                return;

            _isSelected = value;
            Changed(nameof(IsSelected));
        }
    }

    public bool SearchShown
    {
        get => _searchShown;
        set
        {
            if (_searchShown == value)
                return;

            _searchShown = value;
            Changed(nameof(SearchShown));
        }
    }

    private void Changed(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

public sealed class SlotItem : SlotNode
{
    public ObservableCollection<SlotItem> Children { get; } = new();

    public SlotItem? Parent { get; set; }

    public bool Folder { get; set; }

    public override bool IsFolder => Folder;

    public override IList ChildItems => Children;

    public override SlotNode? ParentItem
    {
        get => Parent;
        set => Parent = value as SlotItem;
    }
}

public readonly struct SlotPress
{
    public SlotNode? Node { get; init; }

    public bool Control { get; init; }

    public bool Shift { get; init; }

    public bool Dragged { get; init; }
}

public sealed class SlotRowArgs : EventArgs
{
    public SlotRowArgs(Border row)
    {
        Row = row;
    }

    public Border Row { get; }
}

public sealed class SlotMoveArgs : EventArgs
{
    public SlotMoveArgs(SlotNode node, SlotNode? parent)
    {
        Node = node;
        Parent = parent;
    }

    public SlotNode Node { get; }

    public SlotNode? Parent { get; }

    public bool Cancel { get; set; }
}

public sealed class SlotFolderCommit : EventArgs
{
    public SlotFolderCommit(SlotNode node, string name)
    {
        Node = node;
        Name = name;
    }

    public SlotNode Node { get; }

    public string Name { get; }

    public string Id { get; set; } = "";

    public bool Cancel { get; set; }
}

public sealed class SlotNodeArgs : EventArgs
{
    public SlotNodeArgs(SlotNode node)
    {
        Node = node;
    }

    public SlotNode Node { get; }
}
