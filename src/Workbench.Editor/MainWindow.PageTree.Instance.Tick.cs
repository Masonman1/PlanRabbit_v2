using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Workbench.Editor;

public partial class MainWindow
{
    private bool _instanceTreeHooked;

    protected override void OnInitialized(EventArgs e)
    {
        base.OnInitialized(e);
        EnsureInstanceTree();
    }

    private void EnsureInstanceTree()
    {
        if (_instanceTreeHooked)
            return;

        _instanceTreeHooked = true;
        var descriptor = DependencyPropertyDescriptor.FromProperty(ItemsControl.ItemsSourceProperty, typeof(TreeView));
        descriptor.AddValueChanged(PageTree, OnInstanceTreeSource);
        ((INotifyCollectionChanged)PageItems.Items).CollectionChanged += OnInstanceRowsChanged;
        Activated += OnInstanceActivated;
        Closed += (_, _) => CompositionTarget.Rendering -= OnInstanceFaceFrame;
        CompositionTarget.Rendering += OnInstanceFaceFrame;
        QueueInstanceStructure();
    }

    private void OnInstanceFaceFrame(object? sender, EventArgs e)
    {
        if (_instanceApplying)
            return;

        if (InstanceChildrenChanged())
            SyncInstanceStructure();
        else
            PaintInstanceFaces();
    }

    private bool InstanceChildrenChanged()
    {
        if (!_instanceStructureReady)
            return true;

        return !string.Equals(ActiveInstancePage(), _instanceStructurePage, StringComparison.Ordinal)
            || !string.Equals(Sheet.RecordInstanceId, _instanceStructureArmed, StringComparison.Ordinal);
    }
}
