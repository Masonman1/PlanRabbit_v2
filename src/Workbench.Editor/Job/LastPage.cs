using System.Globalization;
using System.Windows;
using Workbench.Data;

namespace Workbench.Editor;

public static class LastPage
{
    public const string Key = "last-page-id";

    internal static string ShownPageId { get; private set; } = "";

    public static string ShownPage()
    {
        return ShownPageId;
    }

    private static MainWindow? _host;

    public static void Write(string key, string value)
    {
        new JobStore().WriteState(key, value);
    }

    public static string? Read(string key)
    {
        return new JobStore().ReadState(key);
    }

    public static void Show(Window window, long number, string name)
    {
        window.Title = Title(number, name);
        _host = window as MainWindow;
        var store = new JobStore();
        var pages = store.PageIds();
        string? stored = null;
        if (pages.Count > 0)
            stored = store.ReadState(Key);

        ShownPageId = Choose(pages, stored);
        _host?.LoadPagePane();
    }

    public static void SetShown(string? pageId)
    {
        ShownPageId = pageId ?? "";
    }

    public static string Choose(IReadOnlyList<string> pageIds, string? stored)
    {
        if (pageIds is null || pageIds.Count == 0)
            return "";

        if (!string.IsNullOrEmpty(stored))
        {
            foreach (var id in pageIds)
            {
                if (id == stored)
                    return stored;
            }
        }

        return pageIds[0];
    }

    public static string Title(long number, string name)
    {
        return "Plan Workbench Editor "
            + number.ToString(CultureInfo.InvariantCulture)
            + " "
            + name;
    }

    public static void ClearShown()
    {
        ShownPageId = "";
        _host?.ClearPagePane();
        _host = null;
    }
}
