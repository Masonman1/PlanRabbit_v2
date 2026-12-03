Success: Migrate all Record/ call sites from the ViewToPage stub to SheetView.Coordinate.ToPage (and ToView where needed). Update Legend.Drag.cs and Legend.Rows.cs so they no longer call the deleted ReadLegendView.
Files: src/Workbench.Editor/Record/SheetView.GeometryRecordArc.cs, src/Workbench.Editor/Record/SheetView.GeometryFinishLastPoint.cs, src/Workbench.Editor/Record/SheetView.GeometryRecordMove.cs, src/Workbench.Editor/Record/SheetView.GeometryRecordBox.cs, src/Workbench.Editor/Record/SheetView.GeometryRecordClick.cs, src/Workbench.Editor/Page/Legend.Drag.cs, src/Workbench.Editor/Page/Legend.Rows.cs, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- Record arc, last-point, move, box, and click call ToPage.
- Legend.Drag and Legend.Rows call ReadCalibrateView. ReadLegendView stays deleted.
- ViewToPage, PastePageToView, and LegendPageToView remain stubs for callers outside this packet.
