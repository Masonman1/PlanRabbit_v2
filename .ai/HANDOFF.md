Success: Migrate all Select/ call sites from the ViewToPage stub to SheetView.Coordinate.ToPage (and ToView where needed).
Files: src/Workbench.Editor/Select/SheetView.GeometrySelectControlClick.cs, src/Workbench.Editor/Select/SheetView.GeometrySelectShiftClick.cs, src/Workbench.Editor/Select/SheetView.GeometryVertexDrag.cs, src/Workbench.Editor/Select/SheetView.GeometrySelectClick.cs, src/Workbench.Editor/Select/SheetView.GeometryEdgeContext.cs, src/Workbench.Editor/Select/SheetView.GeometryPointInsert.cs, src/Workbench.Editor/Select/SheetView.GeometryContext.cs, src/Workbench.Editor/Select/SheetView.GeometrySectionMove.cs, src/Workbench.Editor/Select/SheetView.GeometrySelectWindow.cs, src/Workbench.Editor/Select/SheetView.GeometryPointEdit.cs, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- Select control-click, shift-click, click, window, vertex drag, edge context, point insert, context, section move, and point edit call ToPage.
- Those call sites are view-to-page only. ToView has no Select caller.
- ViewToPage, PastePageToView, and LegendPageToView remain stubs for callers outside this packet.
