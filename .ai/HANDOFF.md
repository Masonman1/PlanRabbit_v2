Success: Migrate the remaining ViewToPage and LegendPageToView call sites to SheetView.Coordinate.ToPage and ToView. Delete the ViewToPage and LegendPageToView stubs. Phase 1 coordinate foundation is complete.
Files: src/Workbench.Editor/Scale/SheetView.ScaleCalibrate.cs, src/Workbench.Editor/Page/SheetView.LegendToggle.cs, src/Workbench.Editor/Page/PageFitPan.cs, src/Workbench.Editor/Page/LevelPage.cs, src/Workbench.Editor/Page/Legend.cs, src/Workbench.Editor/Scale/ScalePresets.Convert.cs, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- ScaleCalibrate, LegendToggle, PageFitPan, and LevelPage call ToPage.
- PlaceLegend in Legend.cs calls ToView. ViewToPage and LegendPageToView are deleted.
- SheetView.Coordinate.ToPage and ToView are the only view-page conversion. ScalePageId stays in ScalePresets.Convert.cs.
