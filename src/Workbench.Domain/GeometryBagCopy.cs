namespace Workbench.Domain;

public static class GeometryBagCopy
{
    public static void Copy(GeometryBag source, GeometryInstance instance)
    {
        if (instance.Bag.Values.Count > 0)
            return;

        foreach (var entry in source.Values)
            instance.Bag.Values[entry.Key] = entry.Value;
    }
}
