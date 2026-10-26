using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public void GeometryFinishClick(GeometryInstance instance, string pageId, double? pageScale)
    {
        if (Draft.Points.Count < 2)
            return;

        var section = new GeometrySection
        {
            PageId = pageId
        };
        foreach (var point in Draft.Points)
            section.Points.Add(point);

        _geometryStore.WriteSection(instance, section, pageScale);

        Draft.Points.Clear();
        Draft.RubberBandEnd = null;
    }
}
