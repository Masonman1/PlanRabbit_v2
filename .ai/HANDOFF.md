- An open arc is _arcPhase, _arcEnds, and _circleClosed, beside the draft. BindRecordDraft clears them when the draft object changes. GeometryRecordCancel, ArmLinearDraft, and SetDraftKind replace the draft and leave that phase. DisarmSheet calls GeometryRecordArcKey, and that call binds. review.
- A draft point from the keyboard is GeometryRecordTyped, a polar offset from the last point. A draft point from a click is SnapWinner. review.
- A stored box is five points and no edge flags. AddBoxCorners writes that shape. TryStretchBox writes it again. TryStoredBox is the test paint and drag use. review.
- The ortho lock is the nearest checked step inside 5 degrees. Ortho projects that lock from the last draft point. CalibrateLine repeats the lock from the calibrate start, and NearestCalibrateAngle repeats NearestAngle. review.
- The click slop is 5 view pixels. VertexDragSlop lives in GeometryVertexDrag. The finish double-click and the selection window use that const. LastPointViewPixels in GeometryFinishLastPoint is a second 5. review.
- The page id for a finish and a typed length is ScalePageId, and that method returns LastPage.ShownPage when a shown page is set. MeasureCard repeats the shown-page and _openPlace parse in MeasurePageId. review.
- A paper inch is 200 page pixels. GeometryRecordTyped turns feet into pixels with 200. ScaleCalibrate turns the pixel length into paper inches with 200. review.
- A live dragged vertex is DragPoint. The section stroke and the vertex square use DragPoint. TryHoveredStoredPoint measures the stored point. review.
- A painted arc is NoteSnapArc, a SnapCandidate of kind Arc. SnapWinner reads Vertex, Edge, and Guideline. review.
- A vertex square is 8 view pixels. PaintDraft divides 8 by the view scale. PaintVertices divides 8 by the view scale. review.
- The selected rows are the objects in Selection. LoadStoredPage assigns Sections from the store and leaves Selection on the objects it replaced. review.
- Esc clears the selection in OnToolDisarmKey, which calls GeometrySelectClear. ToolDisarm and GeometryRecordCancel leave Selection. review.

## Packet

- One edge hit and one vertex hit. Private measures are gone.
- Files: src/Workbench.Editor/Select/SheetView.GeometrySelectClick.cs, src/Workbench.Editor/Select/SheetView.GeometryVertexDrag.cs, src/Workbench.Editor/Select/SheetView.GeometryPointInsert.cs, src/Workbench.Editor/Select/SheetView.GeometryEdgeContext.cs, src/Workbench.Editor/Select/SheetView.GeometryContext.cs, src/Workbench.Editor/Select/SheetView.GeometryPointEdit.cs, src/Workbench.Editor/Select/SheetView.GeometrySectionMove.cs, src/Workbench.Editor/Paint/SheetView.PaintHover.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
