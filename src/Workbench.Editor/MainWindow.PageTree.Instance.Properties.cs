using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private void EditInstanceProperties(PageTreeNode node)
    {
        if (node.Kind != PageTreeKind.Instance)
            return;

        if (!_instanceNodes.TryGetValue(node, out var info) || info.Instance is not GeometryInstance instance)
            return;

        EditInstanceProperties(instance, FormOpen.PageInstance, info.PageId);
    }

    private void EditInstanceProperties(GeometryInstance instance, FormOpen open, string? pageId)
    {
        if (instance.Id.Length == 0)
            return;

        IReadOnlyList<PropertyKey> keys;
        Dictionary<string, string> values;
        var refusal = "";
        try
        {
            var catalog = new AppCatalog();
            keys = catalog.LoadScaffoldingProperties();
            values = new Dictionary<string, string>(StringComparer.Ordinal);
        }
        catch (Exception error) when (TemplateCatalogFault(error))
        {
            keys = Array.Empty<PropertyKey>();
            values = new Dictionary<string, string>(StringComparer.Ordinal);
            refusal = error.Message;
        }

        if (!FormOpener.Show(this, open, FormOrder(keys), values, refusal, instance, pageId))
            return;

        PaintInstanceFaces();
        RepaintInstanceSections();
        ReloadInstanceLists();
    }
}
