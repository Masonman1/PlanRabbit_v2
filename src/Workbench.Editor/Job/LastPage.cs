using System.Globalization;
using System.Windows;
using Microsoft.Data.Sqlite;
using Workbench.Data;

namespace Workbench.Editor;

public static class LastPage
{
    public const string Key = "last-page-id";

    public static string ShownPage(string? pageId)
    {
        if (pageId is not null)
            return pageId;

        throw new InvalidOperationException("A job is not open.");
    }

    public static string ShownPage(string? folder, string? pageId)
    {
        if (pageId is not null)
            return pageId;

        if (!SessionIsOpen())
            throw new InvalidOperationException("A job is not open.");

        using var held = JobSqlite.Open(folder ?? "", SqliteOpenMode.ReadOnly);
        var store = new JobStore();
        var pages = store.PageIds(held);
        string? stored = null;
        if (pages.Count > 0)
            stored = store.ReadState(held, Key);

        return Choose(pages, stored);
    }

    public static void Write(string? folder, string key, string value)
    {
        if (!SessionIsOpen())
            throw new InvalidOperationException("A job is not open.");

        using var held = JobSqlite.Open(folder ?? "", SqliteOpenMode.ReadWrite);
        new JobStore().WriteState(held, key, value);
    }

    public static void Show(Window window, long number, string name, string? pageId)
    {
        window.Title = Title(number, name);
        if (window is MainWindow host)
            host.LoadPagePane(pageId ?? "");
    }

    public static void SetShown(Window? window, string? pageId)
    {
        _ = window;
        _ = pageId;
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

    public static void ClearShown(Window? window, string? pageId)
    {
        _ = pageId;
        if (window is MainWindow host)
            host.ClearPagePane();
    }

    private static bool SessionIsOpen()
    {
        return Application.Current?.MainWindow is MainWindow main
            && main.Session.Phase == JobSession.State.Open;
    }
}
