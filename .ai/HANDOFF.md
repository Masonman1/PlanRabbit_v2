- The three-point circle is GeometryLength.TryRead. PaintSections.TryArcCircle and GeometryPointInsert.TryInsertCircle write that circle. PaintSections.PositiveTurn writes GeometryLength.PositiveTurn. review.
- A point on that sweep is GeometryLength.TryParam and PointAt. GeometryPointInsert.TryInsertParameter and InsertPointAt write that place. SnapWinner.OnArcSweep writes the same membership test. review.
- A section copy is the page, the length, the points, and the flags. CopyContextSection, CopyEditSection, CopyEdgeSection, CopyInsertSection, CopyDragSection, and CopyMoveSection write that copy. Each of those files writes CopyOnto the same way. review.
- An edit writes the replacement, then deletes the snapshot. CommitEditSection, CommitEdgeSection, CommitInsertSection, CommitDragSection, and CommitMoveSection write that pair. CommitBreak writes two new sections, then deletes the snapshot. review.
- A failed edit deletes the new row and swallows the store error. DropBreakRow, DropEditRow, DropEdgeRow, DropInsertRow, and DropDragRow write that delete. review.
- The nearest point on a segment clamps the projection onto the segment. GeometrySelectClick.DistanceToEdge and SnapEdge.TryClosestOnEdge write that clamp. review.
- A rectangle from two corners is the min and the max of each axis. PaintDraft.BoxRect, PaintSections.TryStoredBox, and GeometryVertexDrag.TryLiveDragRect write that rectangle. GeometrySelectWindow paints the same min and max. review.
- A paper inch is 200 page pixels. ScaleCalibrate.PagePixelsPerPaperInch is that count. GeometryLength.DotsPerInch is 200. review.
- A section walks an arc as two points and a chord as one. PaintSections and GeometrySelectClick write that walk and call ArcEdgePair. GeometryLength.Feet writes the walk and the two-flag test. GeometryPointInsert.TryArcStart writes the two-point step. review.
- The distance between two page points, in view pixels, is DragViewPixels. DistanceToCrossing, EdgeDistance, and NoteSnapVertex write that distance. review.
- A missing view scale is 1. DragViewScale returns that scale. SnapWinner, SnapEdge, SnapCrossing, GeometrySelectClick, GeometryRecordCircle, GeometryFinishLastPoint, PaintHover, PaintDraft, PaintSections, and PaintVertices write the test. review.
- A dash is 8 view pixels on and 5 off. PaintSections.MarchingDash writes that pair. PaintHover.HoverPen writes that pair. review.
- A vertex square is VertexSquareViewPixels. PaintVertices.HoverDistance uses 4 view pixels. review.
- Paste writes each placed section at the page rate, then reloads the page. GeometryPasteSame and GeometryPasteNew write that loop. review.
- A right-click menu opens at the pointer. GeometryContext and GeometryEdgeContext write that menu. review.
- An edge hit is the nearest edge, and a vertex is refused. GeometryPointInsert.HitInsertEdge and GeometryEdgeContext.HitContextEdge write that test. review.
- A new point splits one edge into two flags and keeps the other flags. InsertEditedPoint writes two false flags. InsertArcPoint writes two true flags. review.

## Packet

- Scan the Geometry draw layer for the same code twice. A block or a rule written out in more than one file.
- Files: .ai/HANDOFF.md, .ai/STATUS.md, files.csv
- Deviation: none
