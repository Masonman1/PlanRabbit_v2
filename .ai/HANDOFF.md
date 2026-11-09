- A dash is 8 view pixels on and 5 off. PaintSections.MarchingDash writes that pair. PaintHover.HoverPen writes that pair. review.
- A vertex square is VertexSquareViewPixels. PaintVertices.HoverDistance uses 4 view pixels. review.
- Paste writes each placed section at the page rate, then reloads the page. GeometryPasteSame and GeometryPasteNew write that loop. review.
- A right-click menu opens at the pointer. GeometryContext and GeometryEdgeContext write that menu. review.
- A new point splits one edge into two flags and keeps the other flags. InsertEditedPoint writes two false flags. InsertArcPoint writes two true flags. review.

## Packet

- Hit and rectangle helpers (closest-on-edge clamp, rect-from-corners, edge-hit test, view-pixel distance, missing-scale default) live in one place. Callers use them.
- Files: src/Workbench.Editor/Select/SheetView.ClosestOnEdge.cs, src/Workbench.Editor/Select/SheetView.RectFromCorners.cs, src/Workbench.Editor/Select/SheetView.EdgeHit.cs, src/Workbench.Editor/Select/SheetView.ViewPixels.cs, src/Workbench.Editor/Select/SheetView.ViewScale.cs, src/Workbench.Editor/Select/SheetView.GeometrySelectClick.cs, src/Workbench.Editor/Snap/SheetView.SnapEdge.cs, src/Workbench.Editor/Paint/SheetView.PaintDraft.cs, src/Workbench.Editor/Paint/SheetView.PaintSections.cs, src/Workbench.Editor/Select/SheetView.GeometryVertexDrag.cs, src/Workbench.Editor/Select/SheetView.GeometrySelectWindow.cs, src/Workbench.Editor/Select/SheetView.GeometryPointInsert.cs, src/Workbench.Editor/Select/SheetView.GeometryEdgeContext.cs, src/Workbench.Editor/Snap/SheetView.SnapWinner.cs, src/Workbench.Editor/Snap/SheetView.SnapCrossing.cs, src/Workbench.Editor/Paint/SheetView.PaintHover.cs, src/Workbench.Editor/Paint/SheetView.PaintVertices.cs, src/Workbench.Editor/Record/SheetView.GeometryRecordCircle.cs, src/Workbench.Editor/Record/SheetView.GeometryFinishLastPoint.cs, src/Workbench.Editor/Record/SheetView.GeometryRecordClick.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
