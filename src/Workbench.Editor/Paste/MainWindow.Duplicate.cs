using System.Data.Common;
using System.IO;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    public void Duplicate()
    {
        if (Sheet is null)
            return;

        var source = Sheet.DuplicateSource();
        if (source is null)
            return;

        Duplicate(source);
    }

    public void Duplicate(GeometryInstance instance)
    {
        if (instance is null)
            return;

        if (!JobStore.IsOpen || string.IsNullOrWhiteSpace(JobStore.OpenFolder))
            return;

        var copy = new GeometryInstance
        {
            Id = Guid.NewGuid().ToString("D"),
            ToolId = instance.ToolId ?? "",
            Name = instance.Name ?? "",
            Color = instance.Color ?? "",
            Type = instance.Type ?? ""
        };

        try
        {
            var path = Path.Combine(JobStore.OpenFolder, "project.sqlite");
            new GeometryStore(path).WriteInstance(copy);
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
        }
    }
}

public partial class SheetView
{
    public GeometryInstance? DuplicateSource()
    {
        if (Selection.Count == 0)
            return null;

        var store = DuplicatePasteStore();
        if (store is null)
            return null;

        IReadOnlyList<GeometryInstance> instances;
        try
        {
            instances = store.LoadJob();
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            return null;
        }

        GeometryInstance? source = null;
        foreach (var section in Selection)
        {
            var owner = DuplicateOwner(instances, section);
            if (owner is null)
                return null;

            if (source is null)
                source = owner;
            else if (!string.Equals(source.Id, owner.Id, StringComparison.Ordinal))
                return null;
        }

        return source;
    }

    private static GeometryInstance? DuplicateOwner(
        IReadOnlyList<GeometryInstance> instances,
        GeometrySection section)
    {
        foreach (var instance in instances)
        {
            foreach (var stored in instance.Sections)
            {
                if (SameStoredSection(stored, section))
                    return instance;
            }
        }

        return null;
    }

    private GeometryStore? DuplicatePasteStore()
    {
        if (_geometryStore is not null)
            return _geometryStore;

        if (!JobStore.IsOpen || string.IsNullOrWhiteSpace(JobStore.OpenFolder))
            return null;

        try
        {
            return new GeometryStore(Path.Combine(JobStore.OpenFolder, "project.sqlite"));
        }
        catch (Exception error) when (error is IOException or ArgumentException)
        {
            return null;
        }
    }
}
