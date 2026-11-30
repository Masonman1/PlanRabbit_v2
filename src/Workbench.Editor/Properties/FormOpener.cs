using Workbench.Domain;

namespace Workbench.Editor;

internal enum FormOpen
{
    DefaultTool,
    CustomTool,
    NewInstance,
    PageInstance,
    SummaryInstance
}

internal static class FormOpener
{
    internal static bool Show(
        MainWindow window,
        FormOpen open,
        IReadOnlyList<PropertyKey> keys,
        IDictionary<string, string> values,
        string refusal,
        GeometryInstance? instance = null,
        string? pageId = null,
        string? toolId = null)
    {
        var id = toolId ?? "";
        if (id.Length == 0 && instance is not null)
            id = instance.ToolId ?? "";

        window.EnsureFormLayout();
        try
        {
            return FormDialog.Show(
                window,
                keys,
                refusal,
                Quantity(window, open, instance, pageId),
                KindOf(open, instance),
                id,
                instance,
                values,
                window._openFolder);
        }
        finally
        {
            window.LoadAdvanced();
        }
    }

    private static FormBagKind KindOf(FormOpen open, GeometryInstance? instance)
    {
        if (instance is not null && !string.IsNullOrEmpty(instance.Id))
            return FormBagKind.ExistingInstance;

        if (open == FormOpen.DefaultTool)
            return FormBagKind.DefaultTool;

        if (open == FormOpen.CustomTool)
            return FormBagKind.CustomTool;

        if (open == FormOpen.NewInstance)
            return FormBagKind.NewInstance;

        return FormBagKind.ExistingInstance;
    }

    private static string Quantity(MainWindow window, FormOpen open, GeometryInstance? instance, string? pageId)
    {
        if (open is FormOpen.DefaultTool or FormOpen.CustomTool or FormOpen.NewInstance)
            return "0";

        if (instance is null)
            return "0";

        if (open == FormOpen.PageInstance)
            return ListRowFormat.FormatLength(window.PageListLength(instance, SectionsOnPage(instance, pageId)));

        return ListRowFormat.FormatLength(MainWindow.JobLength(instance));
    }

    private static List<GeometrySection> SectionsOnPage(GeometryInstance instance, string? pageId)
    {
        var sections = new List<GeometrySection>();
        if (string.IsNullOrEmpty(pageId))
            return sections;

        foreach (var section in instance.Sections)
        {
            if (string.Equals(section.PageId, pageId, StringComparison.Ordinal))
                sections.Add(section);
        }

        return sections;
    }
}
