- The nearest point on a segment clamps the projection onto the segment. GeometrySelectClick.DistanceToEdge and SnapEdge.TryClosestOnEdge write that clamp. review.
- A rectangle from two corners is the min and the max of each axis. PaintDraft.BoxRect, PaintSections.TryStoredBox, and GeometryVertexDrag.TryLiveDragRect write that rectangle. GeometrySelectWindow paints the same min and max. review.
- The distance between two page points, in view pixels, is DragViewPixels. DistanceToCrossing, EdgeDistance, and NoteSnapVertex write that distance. review.
- A missing view scale is 1. DragViewScale returns that scale. SnapWinner, SnapEdge, SnapCrossing, GeometrySelectClick, GeometryRecordCircle, GeometryFinishLastPoint, PaintHover, PaintDraft, PaintSections, and PaintVertices write the test. review.
- A dash is 8 view pixels on and 5 off. PaintSections.MarchingDash writes that pair. PaintHover.HoverPen writes that pair. review.
- A vertex square is VertexSquareViewPixels. PaintVertices.HoverDistance uses 4 view pixels. review.
- Paste writes each placed section at the page rate, then reloads the page. GeometryPasteSame and GeometryPasteNew write that loop. review.
- A right-click menu opens at the pointer. GeometryContext and GeometryEdgeContext write that menu. review.
- An edge hit is the nearest edge, and a vertex is refused. GeometryPointInsert.HitInsertEdge and GeometryEdgeContext.HitContextEdge write that test. review.
- A new point splits one edge into two flags and keeps the other flags. InsertEditedPoint writes two false flags. InsertArcPoint writes two true flags. review.

## Packet

- Section structural helpers (copy, commit-then-delete, failed-drop) live in one place. Callers use them.
- Files: src/Workbench.Editor/Select/SheetView.SectionCopy.cs, src/Workbench.Editor/Select/SheetView.SectionCommit.cs, src/Workbench.Editor/Select/SheetView.SectionDrop.cs, src/Workbench.Editor/Select/SheetView.GeometryContext.cs, src/Workbench.Editor/Select/SheetView.GeometryPointEdit.cs, src/Workbench.Editor/Select/SheetView.GeometryEdgeContext.cs, src/Workbench.Editor/Select/SheetView.GeometryPointInsert.cs, src/Workbench.Editor/Select/SheetView.GeometryVertexDrag.cs, src/Workbench.Editor/Select/SheetView.GeometrySectionMove.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
