namespace Workbench.Editor;

public partial class SheetView
{
    public void ApplyScalePreset(string? pageId, ScalePreset preset)
    {
        if (string.IsNullOrEmpty(pageId))
            pageId = ScalePageId();

        if (string.IsNullOrEmpty(pageId))
            return;

        if (!double.IsFinite(preset.FeetPerPaperInch) || preset.FeetPerPaperInch <= 0)
            return;

        _scaleCaption[pageId] = preset.Caption;
        Scale(pageId, preset.FeetPerPaperInch);
    }
}
