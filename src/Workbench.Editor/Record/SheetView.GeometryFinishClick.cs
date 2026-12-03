using System.Windows;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private void AttachFinishInput()
    {
        EnsureModeMove();
    }

    private bool FreehandFinishOpen()
    {
        BindRecordDraft();
        if (_calibrating || _arcPhase != 0)
            return false;

        return ArmedToolId == LinearToolId && DraftKind != BoxKind;
    }

    private void AddBoxCorners(GeometrySection section)
    {
        WriteBox(section, Draft.Points[0], Draft.Points[1]);
    }

    private void AddArcEdgeFlags(GeometrySection section)
    {
        var edges = section.Points.Count - 1;
        if (edges < 1 || _arcEnds.Count == 0)
            return;

        var flags = new bool[edges];
        var curved = false;
        foreach (var end in _arcEnds)
        {
            if (end < 2 || end >= section.Points.Count)
                continue;

            flags[end - 2] = true;
            flags[end - 1] = true;
            curved = true;
        }

        if (!curved)
            return;

        for (var i = 0; i < edges; i++)
            section.EdgeFlags.Add(flags[i]);
    }

    public void FinishFreehandDraft()
    {
        Stop();
    }

    private GeometryInstance? FinishInstance()
    {
        var host = Window.GetWindow(this) as MainWindow;
        if (host?.NextFinish is GeometryInstance armed && !string.IsNullOrEmpty(armed.Id))
            return armed;

        return null;
    }
}
