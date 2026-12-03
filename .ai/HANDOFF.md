Success: Eliminate the remaining dual path for view ↔ page conversion. ToPage and ToView become the only path. Remove the ReadCalibrateView fallback inside the owner and migrate external ReadCalibrateView callers to the owner (or delete the method if it is no longer needed).
Files: src/Workbench.Editor/Page/SheetView.Coordinate.cs, src/Workbench.Editor/Page/Legend.cs, src/Workbench.Editor/Page/Legend.Drag.cs, src/Workbench.Editor/Page/Legend.Rows.cs, src/Workbench.Editor/Scale/ScalePresets.Calibrate.cs, src/Workbench.Editor/Select/SheetView.ViewScale.cs, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- ReadCalibrateView is deleted. ToPage and ToView use the page image transform, then _view when that transform cannot be used.
- ViewScale lives on SheetView.Coordinate and is measured from ToView. Legend drag uses ToPage. LegendMark hashes ToView(0, 0) and ToView(1, 0).
- SheetView.ViewScale.cs is removed. files.json was not on the allow list and still names that path.