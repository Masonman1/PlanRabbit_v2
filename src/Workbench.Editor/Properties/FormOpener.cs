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
        string? pageId = null)
    {
        return FormDialog.Show(
            window,
            keys,
            values,
            refusal,
            Quantity(window, open, instance, pageId),
            Kind(open));
    }

    private static FormBagKind Kind(FormOpen open)
    {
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
