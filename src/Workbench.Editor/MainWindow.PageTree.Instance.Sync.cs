using System.Collections.Specialized;
using System.Data.Common;
using System.IO;
using System.Windows.Threading;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private readonly Dictionary<PageTreeNode, InstanceNodeInfo> _instanceNodes = new();

    private List<GeometryInstance> _instanceRows = new();

    private bool _instanceApplying;

    private bool _instanceStructureQueued;

    private bool _instanceStructureReady;

    private string _instanceStructurePage = "";

    private string _instanceStructureArmed = "";

    private void OnInstanceTreeSource(object? sender, EventArgs e)
    {
        QueueInstanceStructure();
    }

    private void OnInstanceActivated(object? sender, EventArgs e)
    {
        SyncInstanceStructure();
    }

    private void OnInstanceRowsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        QueueInstanceStructure();
    }

    private void QueueInstanceStructure()
    {
        if (_instanceStructureQueued)
            return;

        _instanceStructureQueued = true;
        Dispatcher.BeginInvoke(
            new Action(() =>
            {
                _instanceStructureQueued = false;
                SyncInstanceStructure();
            }),
            DispatcherPriority.Loaded);
    }

    private void SyncInstanceStructure()
    {
        if (_instanceApplying)
            return;

        _instanceApplying = true;
        try
        {
            _instanceStructureReady = true;
            _instanceStructurePage = ActiveInstancePage();
            _instanceStructureArmed = NextFinish?.Id ?? "";

            if (PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            {
                DetachInstanceNodes();
                _instanceRows = new List<GeometryInstance>();
                return;
            }

            _instanceRows = InstanceRows();
            var shown = ReadInstancePages();
            LoadInstanceToolNames();
            SyncInstanceChildren(roots, shown);
            PaintInstanceFaces();
            ShowPageVisibleButtons();
        }
        finally
        {
            _instanceApplying = false;
        }
    }

    private List<GeometryInstance> InstanceRows()
    {
        var rows = new List<GeometryInstance>();
        foreach (var instance in LoadListedInstances())
        {
            if (instance.Id.Length == 0)
                continue;

            rows.Add(instance);
        }

        if (NextFinish is not GeometryInstance armed || armed.Id.Length == 0)
            return rows;

        foreach (var instance in rows)
        {
            if (string.Equals(instance.Id, armed.Id, StringComparison.Ordinal))
                return rows;
        }

        rows.Add(armed);
        return rows;
    }

    private void SyncInstanceChildren(IEnumerable<PageTreeNode> roots, Dictionary<string, bool>? shown)
    {
        var wanted = WantedInstances(roots);
        foreach (var node in _instanceNodes.Keys.ToList())
        {
            if (!_instanceNodes.TryGetValue(node, out var info))
                continue;

            var keep = false;
            foreach (var item in wanted)
            {
                if (!string.Equals(item.Instance.Id, info.InstanceId, StringComparison.Ordinal))
                    continue;

                if (!string.Equals(item.Page.Id, info.PageId, StringComparison.Ordinal))
                    continue;

                if (!ReferenceEquals(node.Parent, item.Page))
                    continue;

                info.Instance = item.Instance;
                if (shown is not null)
                    info.Visible = PageShown(shown, item.Instance.Id, item.Page.Id);
                keep = true;
                break;
            }

            if (keep)
                continue;

            node.Parent?.Children.Remove(node);
            node.Parent = null;
            _instanceNodes.Remove(node);
        }

        foreach (var item in wanted)
        {
            if (InstanceNodeExists(item))
                continue;

            var child = new PageTreeNode
            {
                Kind = PageTreeKind.Instance,
                Name = InstanceToolName(item.Instance),
                Parent = item.Page,
                ParentId = item.Page.Id
            };
            _instanceNodes[child] = new InstanceNodeInfo
            {
                InstanceId = item.Instance.Id,
                PageId = item.Page.Id,
                Instance = item.Instance,
                Visible = shown is null || PageShown(shown, item.Instance.Id, item.Page.Id)
            };
            item.Page.Children.Add(child);
            RevealInstancePage(item.Page);
        }
    }

    private bool InstanceNodeExists(InstancePlace item)
    {
        foreach (var pair in _instanceNodes)
        {
            if (!string.Equals(pair.Value.InstanceId, item.Instance.Id, StringComparison.Ordinal))
                continue;

            if (!string.Equals(pair.Value.PageId, item.Page.Id, StringComparison.Ordinal))
                continue;

            if (ReferenceEquals(pair.Key.Parent, item.Page))
                return true;
        }

        return false;
    }

    private List<InstancePlace> WantedInstances(IEnumerable<PageTreeNode> roots)
    {
        var pages = new List<PageTreeNode>();
        CollectInstancePages(roots, pages);
        var active = ActiveInstancePage();
        var wanted = new List<InstancePlace>();
        foreach (var page in pages)
        {
            foreach (var instance in _instanceRows)
            {
                if (OnInstancePage(instance, page.Id) || ArmedOnPage(instance, page.Id, active))
                    wanted.Add(new InstancePlace(page, instance));
            }
        }

        return wanted;
    }

    private static void CollectInstancePages(IEnumerable<PageTreeNode> nodes, List<PageTreeNode> pages)
    {
        foreach (var node in nodes)
        {
            if (node.Kind != PageTreeKind.Folder && node.Id.Length > 0)
                pages.Add(node);

            if (node.Children.Count > 0)
                CollectInstancePages(node.Children, pages);
        }
    }

    private void RevealInstancePage(PageTreeNode page)
    {
        Reveal(page);
        var item = PageTree.ContainerOf(page);
        if (item is null || item.IsExpanded)
            return;

        item.IsExpanded = true;
    }

    private void DetachInstanceNodes()
    {
        foreach (var node in _instanceNodes.Keys.ToList())
        {
            node.Parent?.Children.Remove(node);
            node.Parent = null;
        }

        _instanceNodes.Clear();
    }

    private void ApplyStoredInstances(string? pageId)
    {
        foreach (var tab in _sheetTabsOpen)
        {
            if (tab.PageId.Length == 0)
                continue;

            if (pageId is not null && !string.Equals(tab.PageId, pageId, StringComparison.Ordinal))
                continue;

            try
            {
                tab.View.ShowStoredSections(tab.PageId);
            }
            catch (Exception error) when (error is InvalidOperationException
                or IOException
                or ArgumentException
                or DbException)
            {
            }
        }

        SyncInstanceStructure();
        ReloadInstanceLists();
    }

    private readonly struct InstancePlace
    {
        public InstancePlace(PageTreeNode page, GeometryInstance instance)
        {
            Page = page;
            Instance = instance;
        }

        public PageTreeNode Page { get; }

        public GeometryInstance Instance { get; }
    }
}
