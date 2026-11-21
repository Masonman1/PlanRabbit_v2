namespace Workbench.Editor;

public partial class AdvancedView
{
    private void ApplyBagFilter()
    {
        if (!FormOpener.HasBag || _keys is null)
            return;

        var allowed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var key in _keys)
        {
            if (string.IsNullOrEmpty(key?.Key))
                continue;

            allowed.Add(key.Key);
        }

        var kept = new List<GridRow>(_rows.Count);
        GridRow? category = null;
        var started = false;
        foreach (var row in _rows)
        {
            if (row.IsCategory)
            {
                category = row;
                started = false;
                continue;
            }

            if (!allowed.Contains(row.Key))
                continue;

            if (category is not null && !started)
            {
                kept.Add(category);
                started = true;
            }

            kept.Add(row);
        }

        _rows.Clear();
        _rows.AddRange(kept);
    }
}
