- A section copy is the page, the length, the points, and the flags. CopyContextSection, CopyEditSection, CopyEdgeSection, CopyInsertSection, CopyDragSection, and CopyMoveSection write that copy. Each of those files writes CopyOnto the same way. review.
- An edit writes the replacement, then deletes the snapshot. CommitEditSection, CommitEdgeSection, CommitInsertSection, CommitDragSection, and CommitMoveSection write that pair. CommitBreak writes two new sections, then deletes the snapshot. review.
- A failed edit deletes the new row and swallows the store error. DropBreakRow, DropEditRow, DropEdgeRow, DropInsertRow, and DropDragRow write that delete. review.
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

- Geometry math (three-point circle, sweep membership, 200 dpi constant, arc-as-two-points walk) lives in GeometryLength. Callers use it.
- Files: src/Workbench.Domain/GeometryLength.cs, src/Workbench.Editor/Paint/SheetView.PaintSections.cs, src/Workbench.Editor/Snap/SheetView.SnapWinner.cs, src/Workbench.Editor/Select/SheetView.GeometryPointInsert.cs, src/Workbench.Editor/Select/SheetView.GeometrySelectClick.cs, src/Workbench.Editor/Scale/SheetView.ScaleCalibrate.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
