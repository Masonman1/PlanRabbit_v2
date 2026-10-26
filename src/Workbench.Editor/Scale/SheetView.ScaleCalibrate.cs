using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public void ScaleCalibrate(string currentPageId, GeometryPoint start, GeometryPoint end, double enteredFeet)
    {
        if (start == end)
            return;

        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var paperInches = Math.Sqrt((dx * dx) + (dy * dy)) / 200;
        Scale(currentPageId, enteredFeet / paperInches);
    }
}
