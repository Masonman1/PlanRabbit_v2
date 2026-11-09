namespace Workbench.Editor;

public partial class SheetView
{
    private double ViewScale()
    {
        ReadCalibrateView(out var scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            return 1;

        return scale;
    }
}
