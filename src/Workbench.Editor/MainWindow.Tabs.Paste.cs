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
        var window = Window.GetWindow(to) ?? Application.Current?.MainWindow;
        if (window is not null)
            to.EnsurePastePageWatch(window);

        to.GeometryPastePage(to.PasteTargetPage());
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
