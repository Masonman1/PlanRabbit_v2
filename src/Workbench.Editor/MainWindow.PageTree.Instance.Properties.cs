using System.Windows;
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

        EditInstanceProperties(instance);
    }

    private void EditInstanceProperties(GeometryInstance instance)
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
            foreach (var key in keys)
            {
                instance.Bag.Values.TryGetValue(key.Key, out var stored);
                values[key.Key] = stored ?? "";
            }

            var instanceName = (instance.Name ?? "").Trim();
            if (instanceName.Length > 0)
                values[AppCatalog.ScaffoldName] = instanceName;

            var color = instance.Color ?? "";
            if (color.Length > 0)
                values[AppCatalog.ScaffoldColor] = color;
        }
        catch (Exception error) when (TemplateCatalogFault(error))
        {
            keys = Array.Empty<PropertyKey>();
            values = new Dictionary<string, string>(StringComparer.Ordinal);
            refusal = error.Message;
        }

        var quantity = ListRowFormat.FormatLength(JobLength(instance));
        HoldFormBag(FormBagKind.ExistingInstance);
        try
        {
            if (!FormDialog.Show(this, FormOrder(keys), values, refusal, quantity))
                return;
        }
        finally
        {
            ClearFormBag();
        }

        values.TryGetValue(AppCatalog.ScaffoldName, out var entered);
        var typed = (entered ?? "").Trim();
        var name = typed.Length == 0 ? (instance.Name ?? "") : typed;
        var previousName = instance.Name ?? "";
        var previousColor = instance.Color ?? "";
        var previousBag = CopyBag(instance.Bag);
        instance.Name = name;
        if (values.TryGetValue(AppCatalog.ScaffoldColor, out var editedColor))
            instance.Color = editedColor ?? "";

        foreach (var pair in values)
            instance.Bag.Values[pair.Key] = pair.Value ?? "";

        instance.Bag.Values.Remove(AppCatalog.ScaffoldTakeoff);
        instance.Bag.Values[AppCatalog.ScaffoldName] = name;
        try
        {
            SaveInstanceFace(instance);
        }
        catch (Exception error)
        {
            instance.Name = previousName;
            instance.Color = previousColor;
            RestoreBag(instance.Bag, previousBag);
            MessageBox.Show(this, error.Message, "Instance", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        ShareInstanceProperties(instance);
        PaintInstanceFaces();
        RepaintInstanceSections();
        ReloadInstanceLists();
    }

    private void ShareInstanceProperties(GeometryInstance source)
    {
        foreach (var row in _instanceRows)
            CopyInstanceProperties(source, row);

        foreach (var pair in _instanceNodes)
        {
            if (pair.Value.Instance is GeometryInstance other)
                CopyInstanceProperties(source, other);
        }

        if (NextFinish is GeometryInstance armed)
            CopyInstanceProperties(source, armed);
    }

    private static void CopyInstanceProperties(GeometryInstance source, GeometryInstance row)
    {
        if (ReferenceEquals(row, source) || !string.Equals(row.Id, source.Id, StringComparison.Ordinal))
            return;

        row.Name = source.Name;
        row.Color = source.Color;
        foreach (var pair in source.Bag.Values)
            row.Bag.Values[pair.Key] = pair.Value ?? "";

        row.Bag.Values.Remove(AppCatalog.ScaffoldTakeoff);
    }

    private static Dictionary<string, string> CopyBag(GeometryBag bag)
    {
        var copy = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in bag.Values)
            copy[pair.Key] = pair.Value ?? "";

        return copy;
    }

    private static void RestoreBag(GeometryBag bag, Dictionary<string, string> copy)
    {
        bag.Values.Clear();
        foreach (var pair in copy)
            bag.Values[pair.Key] = pair.Value;
    }
}
