using System.Windows;
using Workbench.Domain;

namespace Workbench.Editor;

internal enum PropertySurface
{
    Instance,
    DefaultTool,
    CustomTool,
    Developer
}

internal readonly struct PropertyCommandRow
{
    public string Group { get; init; }

    public string Name { get; init; }

    public bool Locked { get; init; }

    public bool Primitive { get; init; }

    public bool Selected { get; init; }
}

internal static class PropertyRowCommands
{
    public static bool AllowNew(PropertySurface surface)
    {
        return surface != PropertySurface.Instance;
    }

    public static bool AllowEdit(PropertySurface surface, PropertyCommandRow row)
    {
        return Allowed(surface, row);
    }

    public static bool AllowDelete(PropertySurface surface, PropertyCommandRow row)
    {
        return Allowed(surface, row);
    }

    public static bool TryNew(
        Window? owner,
        PropertySurface surface,
        IReadOnlyList<string>? groups,
        out PropertyEdit edited)
    {
        edited = default;
        if (!AllowNew(surface))
            return false;

        return EditPropertyDialog.TryShow(
            owner,
            true,
            "",
            "",
            "",
            "",
            0,
            0,
            false,
            groups,
            out edited);
    }

    public static bool TryEdit(
        Window? owner,
        PropertySurface surface,
        PropertyCommandRow row,
        string type,
        string units,
        int decimalPlaces,
        int hidden,
        out PropertyEdit edited,
        string advancedGroup = "",
        Action<PropertyEdit>? saved = null)
    {
        edited = default;
        if (!AllowEdit(surface, row))
            return false;

        var advancedGroups = surface is PropertySurface.DefaultTool or PropertySurface.CustomTool;
        return EditPropertyDialog.TryShow(
            owner,
            false,
            row.Group ?? "",
            row.Name ?? "",
            type ?? "",
            units ?? "",
            decimalPlaces,
            hidden,
            row.Locked,
            null,
            out edited,
            advancedGroups,
            advancedGroups ? (advancedGroup ?? "") : "",
            saved);
    }

    private static bool Allowed(PropertySurface surface, PropertyCommandRow row)
    {
        return surface != PropertySurface.Instance
            && row.Selected
            && !row.Locked
            && !row.Primitive
            && (row.Name ?? "").Length > 0;
    }
}
