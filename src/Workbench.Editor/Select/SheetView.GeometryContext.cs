using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private bool _contextHooked;

    public bool GeometryBreak(double x, double y)
    {
        if (ArmedToolId.Length > 0)
            return false;

        if (!HitContextVertex(x, y, out var section, out var point) || section is null)
            return false;

        var index = section.PointIndex(point);
        if (index <= 0 || index >= section.Points.Count - 1)
            return false;

        var snapshot = CopyContextSection(section);
        var piece1 = SliceContext(section, 0, index);
        var piece2 = SliceContext(section, index, section.Points.Count - 1);
        if (piece1.Points.Count < 2 || piece2.Points.Count < 2)
            return false;

        if (!SectionCommit(snapshot, piece1, piece2))
            return false;

        CopyContextOnto(section, piece1);
        var next = new List<GeometrySection>();
        foreach (var item in Sections)
        {
            next.Add(item);
            if (ReferenceEquals(item, section))
                next.Add(piece2);
        }

        Sections = next;
        if (!Selection.Contains(section))
            Selection.Add(section);

        InvalidateOverlay();
        if (Window.GetWindow(this) is MainWindow host)
            host.RefreshInstanceLists();
        return true;
    }

    private void ArmVertexContext()
    {
        if (_contextHooked)
            return;

        _contextHooked = true;
        PreviewMouseRightButtonUp += OnVertexContextUp;
    }

    private void OnVertexContextUp(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || e.ChangedButton != MouseButton.Right)
            return;

        if (ArmedToolId.Length > 0)
            return;

        var page = ToPage(e.GetPosition(this));
        if (!HitContextVertex(page.X, page.Y, out _, out _))
            return;

        var delete = new MenuItem { Header = "Delete point" };
        delete.Click += (_, _) => GeometryPointEdit(page.X, page.Y);
        var split = new MenuItem { Header = "Break" };
        split.Click += (_, _) => GeometryBreak(page.X, page.Y);
        OpenContextMenu(e, delete, split);
    }

    private bool HitContextVertex(double x, double y, out GeometrySection? section, out GeometryPoint point)
    {
        if (!HitDragVertex(x, y, out section, out point) || section is null || ContextThroughPoint(section, point))
        {
            section = null;
            point = default;
            return false;
        }

        return true;
    }

    private static bool ContextThroughPoint(GeometrySection section, GeometryPoint point)
    {
        var index = section.PointIndex(point);
        if (index <= 0 || index >= section.Points.Count - 1)
            return false;

        var left = section.Points[index - 1].Ordinal;
        var here = section.Points[index].Ordinal;
        return GeometryLength.FlagAt(section.EdgeFlags, left)
            && GeometryLength.FlagAt(section.EdgeFlags, here);
    }

    private static GeometrySection SliceContext(GeometrySection source, int from, int to)
    {
        var piece = new GeometrySection
        {
            PageId = source.PageId,
            Closed = source.Closed && from == 0 && to == source.Points.Count - 1
        };
        var sectionId = source.Points.Count == 0 ? 0 : source.Points[0].SectionId;
        for (var i = from; i <= to; i++)
            piece.Points.Add(source.Points[i]);
        for (var i = from; i < to; i++)
        {
            var ordinal = source.Points[i].Ordinal;
            piece.EdgeFlags.Add(new GeometryEdgeFlag(
                sectionId,
                piece.EdgeFlags.Count,
                GeometryLength.FlagAt(source.EdgeFlags, ordinal)));
        }

        piece.Renumber();
        return piece;
    }

    private static GeometrySection CopyContextSection(GeometrySection section)
    {
        var copy = new GeometrySection();
        SectionCopy.Copy(copy, section);
        return copy;
    }

    private static void CopyContextOnto(GeometrySection target, GeometrySection source)
    {
        SectionCopy.Copy(target, source);
    }

}
