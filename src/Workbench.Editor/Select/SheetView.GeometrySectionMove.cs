using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const double SectionMoveHit = 8;

    private bool _sectionMoveHooked;

    private bool _sectionMoveActive;

    private bool _sectionMoveCaptured;

    private GeometryPoint _sectionMoveStart;

    public bool GeometrySectionMove(double startX, double startY, double endX, double endY, bool alt)
    {
        if (!alt || !MoveFinite(startX, startY) || !MoveFinite(endX, endY))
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
                section.Points[i] = new GeometryPoint(point.X + dx, point.Y + dy);
            }

            if (!CommitMoveSection(section, snapshot))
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

        var page = ViewToPage(e.GetPosition(this));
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
        var page = ViewToPage(e.GetPosition(this));
        if (captured && IsMouseCaptured)
            ReleaseMouseCapture();

        if (GeometrySectionMove(start.X, start.Y, page.X, page.Y, true))
            e.Handled = true;
    }

    private void OnSectionMoveLost(object sender, MouseEventArgs e)
    {
        _sectionMoveActive = false;
        _sectionMoveCaptured = false;
    }

    private bool HitSelectedSection(double x, double y)
    {
        if (!MoveFinite(x, y))
            return false;

        var scale = MoveViewScale();
        var best = double.PositiveInfinity;
        GeometrySection? found = null;
        foreach (var section in Sections)
        {
            if (section.Points.Count < 2)
                continue;

            for (var i = 1; i < section.Points.Count; i++)
            {
                var distance = DistanceForMove(x, y, section.Points[i - 1], section.Points[i]) * scale;
                if (!double.IsFinite(distance) || distance >= best)
                    continue;

                best = distance;
                found = section;
            }
        }

        return found is not null && best <= SectionMoveHit && Selection.Contains(found);
    }

    private double MoveViewScale()
    {
        ReadCalibrateView(out var scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            return 1;

        return scale;
    }

    private static double DistanceForMove(double x, double y, GeometryPoint start, GeometryPoint end)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var lengthSquared = (dx * dx) + (dy * dy);
        if (lengthSquared == 0)
        {
            var px = x - start.X;
            var py = y - start.Y;
            return Math.Sqrt((px * px) + (py * py));
        }

        var t = ((x - start.X) * dx + (y - start.Y) * dy) / lengthSquared;
        if (t < 0)
            t = 0;
        else if (t > 1)
            t = 1;

        var cx = start.X + (t * dx);
        var cy = start.Y + (t * dy);
        var ex = x - cx;
        var ey = y - cy;
        return Math.Sqrt((ex * ex) + (ey * ey));
    }

    private bool CommitMoveSection(GeometrySection section, GeometrySection snapshot)
    {
        var instance = InstanceForMove(snapshot);
        if (instance is null)
            return false;

        var rate = FeetPerPaperInch(section.PageId);
        // Write the replacement before deleting the old row so the last section keeps its instance.
        _geometryStore.WriteSection(instance, section, rate == 0 ? null : rate);
        _geometryStore.DeleteSection(instance.Id, snapshot);
        return true;
    }

    private GeometryInstance? InstanceForMove(GeometrySection section)
    {
        if (_geometryStore is null)
            return null;

        foreach (var instance in _geometryStore.LoadJob())
        {
            foreach (var stored in instance.Sections)
            {
                if (SameStoredSection(stored, section))
                    return instance;
            }
        }

        return null;
    }

    private static GeometrySection CopyMoveSection(GeometrySection section)
    {
        var copy = new GeometrySection
        {
            PageId = section.PageId,
            Length = section.Length
        };
        foreach (var point in section.Points)
            copy.Points.Add(point);
        foreach (var flag in section.EdgeFlags)
            copy.EdgeFlags.Add(flag);
        return copy;
    }

    private static void CopyMoveOnto(GeometrySection target, GeometrySection source)
    {
        target.PageId = source.PageId;
        target.Length = source.Length;
        target.Points.Clear();
        foreach (var point in source.Points)
            target.Points.Add(point);
        target.EdgeFlags.Clear();
        foreach (var flag in source.EdgeFlags)
            target.EdgeFlags.Add(flag);
    }

    private static bool MoveFinite(double x, double y)
    {
        return double.IsFinite(x) && double.IsFinite(y);
    }
}
