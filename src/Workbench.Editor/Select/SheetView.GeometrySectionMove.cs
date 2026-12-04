using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private bool _sectionMoveHooked;

    private bool _sectionMoveActive;

    private bool _sectionMoveCaptured;

    private GeometryPoint _sectionMoveStart;

    public bool GeometrySectionMove(double startX, double startY, double endX, double endY, bool alt)
    {
        if (!alt || !Finite(startX, startY) || !Finite(endX, endY))
            return false;

        var dx = endX - startX;
        var dy = endY - startY;
        if (dx == 0 && dy == 0)
            return false;

        if (!HitSelectedSection(startX, startY))
            return false;

        var moved = false;
        var seen = new HashSet<GeometrySection>();
        foreach (var section in Selection.ToList())
        {
            if (!seen.Add(section))
                continue;

            var snapshot = CopyMoveSection(section);
            for (var i = 0; i < section.Points.Count; i++)
            {
                var point = section.Points[i];
                section.Points[i] = point with { X = point.X + dx, Y = point.Y + dy };
            }

            if (!SectionCommit(snapshot, section))
            {
                CopyMoveOnto(section, snapshot);
                continue;
            }

            moved = true;
        }

        return moved;
    }

    private void ArmSectionMove()
    {
        if (_sectionMoveHooked)
            return;

        _sectionMoveHooked = true;
        PreviewMouseLeftButtonDown += OnSectionMoveDown;
        PreviewMouseLeftButtonUp += OnSectionMoveUp;
        LostMouseCapture += OnSectionMoveLost;
    }

    private void OnSectionMoveDown(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || e.ChangedButton != MouseButton.Left || e.ClickCount > 1)
            return;

        if ((Keyboard.Modifiers & ModifierKeys.Alt) != ModifierKeys.Alt)
            return;

        var page = ToPage(e.GetPosition(this));
        if (!HitSelectedSection(page.X, page.Y))
            return;

        _sectionMoveActive = true;
        _sectionMoveStart = page;
        _sectionMoveCaptured = CaptureMouse();
    }

    private void OnSectionMoveUp(object sender, MouseButtonEventArgs e)
    {
        if (!_sectionMoveActive || e.ChangedButton != MouseButton.Left)
            return;

        var start = _sectionMoveStart;
        var captured = _sectionMoveCaptured;
        _sectionMoveActive = false;
        _sectionMoveCaptured = false;
        var page = ToPage(e.GetPosition(this));
        if (captured && IsMouseCaptured)
            ReleaseMouseCapture();

        if (GeometrySectionMove(start.X, start.Y, page.X, page.Y, true))
        {
            e.Handled = true;
            InvalidateOverlay();
        }
    }

    private void OnSectionMoveLost(object sender, MouseEventArgs e)
    {
        _sectionMoveActive = false;
        _sectionMoveCaptured = false;
    }

    private bool HitSelectedSection(double x, double y)
    {
        return TryNearestSection(x, y, out var nearest)
            && nearest is not null
            && Selection.Contains(nearest);
    }

    private static GeometrySection CopyMoveSection(GeometrySection section)
    {
        var copy = new GeometrySection();
        SectionCopy.Copy(copy, section);
        return copy;
    }

    private static void CopyMoveOnto(GeometrySection target, GeometrySection source)
    {
        SectionCopy.Copy(target, source);
    }
}
