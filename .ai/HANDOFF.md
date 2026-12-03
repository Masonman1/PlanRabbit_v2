Success: Hover, selection, and vertex drag run through the explicit mode owner. Vertex drag is a mode. Selection and hover are flags or short-lived modes. Mouse move dispatches only through the single entry point. No dual path.
Files: src/Workbench.Editor/Page/SheetView.Mode.cs, src/Workbench.Editor/Select/SheetView.GeometrySelectClick.cs, src/Workbench.Editor/Select/SheetView.GeometrySelectControlClick.cs, src/Workbench.Editor/Select/SheetView.GeometrySelectShiftClick.cs, src/Workbench.Editor/Select/SheetView.GeometrySelectWindow.cs, src/Workbench.Editor/Select/SheetView.GeometryVertexDrag.cs, src/Workbench.Editor/Paint/SheetView.PaintHover.cs, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- EnterVertexDrag is the only SheetMode.VertexDrag assignment. LeaveVertexDrag is the only leave. EndVertexDrag calls it.
- OnModeClick dispatches select click, control-click, shift-click, and the select window after the linear click. OnModeUp and OnModeLost are the mouse-up and capture-lost paths.
- Hover paints from PaintOverlay. Mouse move still goes through OnModeMouseMove to ApplyRecordPointer, which sets the live overlay flag. The hover MouseLeave invalidate is gone.
