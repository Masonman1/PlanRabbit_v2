using System.Globalization;

namespace Workbench.Editor;

internal sealed class FormSheet
{
    internal const double DefaultWidth = 440;

    internal const double DefaultHeight = 320;

    private readonly IList<AdvancedTree.AdvancedRow> _rows;

    internal FormSheet(IList<AdvancedTree.AdvancedRow> rows, string? gridWidth, string? gridHeight)
    {
        _rows = rows;
        GridWidth = gridWidth ?? "";
        GridHeight = gridHeight ?? "";
    }

    internal string GridWidth { get; private set; }

    internal string GridHeight { get; private set; }

    internal double ExtentWidth()
    {
        return Size(GridWidth, DefaultWidth);
    }

    internal double ExtentHeight()
    {
        return Size(GridHeight, DefaultHeight);
    }

    internal void SetExtent(double width, double height)
    {
        var snappedWidth = FormFields.Snap(width);
        var snappedHeight = FormFields.Snap(height);
        if (ExtentWidth() == snappedWidth && ExtentHeight() == snappedHeight
            && GridWidth.Length > 0
            && GridHeight.Length > 0)
            return;

        GridWidth = Text(snappedWidth);
        GridHeight = Text(snappedHeight);
    }

    internal List<AdvancedTree.AdvancedRow> Checked()
    {
        var rows = new List<AdvancedTree.AdvancedRow>();
        foreach (var row in _rows)
        {
            if (!row.OnForm || string.IsNullOrEmpty(row.Name))
                continue;

            rows.Add(row);
        }

        rows.Sort(Compare);
        return rows;
    }

    internal bool TryPosition(string key, out double x, out double y)
    {
        x = 0;
        y = 0;
        var row = Find(key);
        if (row is null || !Number(row.FormX, out x) || !Number(row.FormY, out y))
            return false;

        x = FormFields.Clamp(FormFields.SnapGap(x), ExtentWidth());
        y = FormFields.Clamp(FormFields.SnapGap(y), ExtentHeight());
        return true;
    }

    internal void SetPosition(string key, double x, double y)
    {
        var row = Find(key);
        if (row is null)
            return;

        var snappedX = FormFields.Clamp(FormFields.SnapGap(x), ExtentWidth());
        var snappedY = FormFields.Clamp(FormFields.SnapGap(y), ExtentHeight());
        if (TryPosition(key, out var storedX, out var storedY) && storedX == snappedX && storedY == snappedY)
            return;

        row.FormX = Text(snappedX);
        row.FormY = Text(snappedY);
    }

    internal bool TryWidth(string key, out double width)
    {
        width = 0;
        var row = Find(key);
        if (row is null || !Number(row.FormWidth, out width))
            return false;

        width = FormFields.Snap(width);
        return true;
    }

    internal void SetWidth(string key, double width)
    {
        var row = Find(key);
        if (row is null)
            return;

        row.FormWidth = Text(FormFields.Snap(width));
    }

    internal bool TryHeight(string key, out double height)
    {
        height = 0;
        var row = Find(key);
        if (row is null || !Number(row.FormHeight, out height))
            return false;

        height = FormFields.Snap(height);
        return true;
    }

    internal void SetHeight(string key, double height)
    {
        var row = Find(key);
        if (row is null)
            return;

        row.FormHeight = Text(FormFields.Snap(height));
    }

    internal bool TryGap(string key, out double gap)
    {
        gap = 0;
        var row = Find(key);
        if (row is null || !Number(row.FormLabelGap, out gap))
            return false;

        gap = FormFields.SnapGap(gap);
        return true;
    }

    internal void SetGap(string key, double gap)
    {
        var row = Find(key);
        if (row is null)
            return;

        row.FormLabelGap = Text(FormFields.SnapGap(gap));
    }

    internal bool TryLeading(string key, out double gap)
    {
        gap = 0;
        var row = Find(key);
        if (row is null || !Number(row.FormLeadingGap, out gap))
            return false;

        gap = FormFields.SnapGap(gap);
        return true;
    }

    internal void SetLeading(string key, double gap)
    {
        var row = Find(key);
        if (row is null)
            return;

        row.FormLeadingGap = Text(FormFields.SnapGap(gap));
    }

    private AdvancedTree.AdvancedRow? Find(string key)
    {
        if (string.IsNullOrEmpty(key))
            return null;

        foreach (var row in _rows)
        {
            if (string.Equals(row.Name, key, StringComparison.Ordinal))
                return row;
        }

        return null;
    }

    private static int Compare(AdvancedTree.AdvancedRow left, AdvancedTree.AdvancedRow right)
    {
        var order = left.FormOrder.CompareTo(right.FormOrder);
        if (order != 0)
            return order;

        order = left.OrderIndex.CompareTo(right.OrderIndex);
        if (order != 0)
            return order;

        return string.Compare(left.Name, right.Name, StringComparison.Ordinal);
    }

    private double Size(string text, double fallback)
    {
        if (!Number(text, out var value))
            return fallback;

        return FormFields.Snap(value);
    }

    private static bool Number(string? text, out double value)
    {
        value = 0;
        if (string.IsNullOrEmpty(text))
            return false;

        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && double.IsFinite(value);
    }

    private static string Text(double value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }
}
