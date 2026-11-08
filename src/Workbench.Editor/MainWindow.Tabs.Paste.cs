using System.Reflection;
using System.Windows;

namespace Workbench.Editor;

public partial class MainWindow
{
    private static void MovePaste(SheetView? from, SheetView? to)
    {
        if (from is null || to is null || ReferenceEquals(from, to))
            return;

        if (ReadSheetField(from, "_paste") is not GeometryPaste paste || !paste.Armed)
            return;

        var pointer = ReadSheetField(from, "_pastePointer");
        WriteSheetField(from, "_paste", null);
        WriteSheetField(from, "_pastePointer", null);
        from.ShowPasteGhost();
        WriteSheetField(to, "_paste", paste);
        WriteSheetField(to, "_pastePointer", pointer);
        AimPaste(to);
    }

    internal static void FollowPaste(SheetView? to)
    {
        var host = PageBannerHost();
        if (host is null || to is null)
            return;

        var from = host.ArmedPasteSheet(to);
        if (from is null)
        {
            if (ReadSheetField(to, "_paste") is not GeometryPaste paste || !paste.Armed)
                return;

            AimPaste(to);
            return;
        }

        MovePaste(from, to);
    }

    private static void AimPaste(SheetView to)
    {
        var window = Window.GetWindow(to) ?? Application.Current?.MainWindow;
        if (window is not null)
            to.EnsurePastePageWatch(window);

        to.GeometryPastePage(to.PasteTargetPage());
    }

    private SheetView? ArmedPasteSheet(SheetView except)
    {
        SheetView? armed = null;
        ConsiderPaste(ref armed, _sheetStandby, except);
        foreach (var tab in _sheetTabsOpen)
            ConsiderPaste(ref armed, tab.View, except);

        ConsiderPaste(ref armed, _pageBannerWindow?.View, except);
        return armed;
    }

    private static void ConsiderPaste(ref SheetView? armed, SheetView? view, SheetView except)
    {
        if (view is null || ReferenceEquals(view, except))
            return;

        if (ReadSheetField(view, "_paste") is GeometryPaste paste && paste.Armed)
            armed = view;
    }

    private static object? ReadSheetField(SheetView view, string name)
    {
        return typeof(SheetView).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(view);
    }

    private static void WriteSheetField(SheetView view, string name, object? value)
    {
        typeof(SheetView).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(view, value);
    }
}
