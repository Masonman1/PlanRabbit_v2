Success: Create the geometry-rewrite branch and introduce one owner for view ↔ page coordinate conversion and the zoom/pan transform.
Files: src/Workbench.Editor/Scale/ScalePresets.Convert.cs, src/Workbench.Editor/Scale/ScalePresets.Calibrate.cs, src/Workbench.Editor/Page/SheetView.PageTransform.cs, src/Workbench.Editor/Page/Legend.cs, src/Workbench.Editor/Paste/SheetView.GeometryPasteGhost.cs, src/Workbench.Editor/Page/SheetView.Coordinate.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- SheetView.Coordinate.cs owns ToPage, ToView, PageViewTransform, and ReadCalibrateView.
- ViewToPage, PastePageToView, and LegendPageToView are stubs with no conversion math.
- ReadLegendView is gone. Legend.Drag.cs and Legend.Rows.cs still call it, so this branch does not build.
