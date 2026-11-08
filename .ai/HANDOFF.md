- An open arc is _arcPhase, _arcEnds, and _circleClosed, beside the draft. BindRecordDraft clears them when the draft object changes. GeometryRecordCancel, ArmLinearDraft, and SetDraftKind replace the draft and leave that phase. DisarmSheet calls GeometryRecordArcKey, and that call binds. review.
- A draft point from the keyboard is GeometryRecordTyped, a polar offset from the last point. A draft point from a click is SnapWinner. review.
- A stored box is five points and no edge flags. AddBoxCorners writes that shape. TryStretchBox writes it again. TryStoredBox is the test paint and drag use. review.
- The ortho lock is the nearest checked step inside 5 degrees. Ortho projects that lock from the last draft point. CalibrateLine repeats the lock from the calibrate start, and NearestCalibrateAngle repeats NearestAngle. review.
- The page id for a finish and a typed length is ScalePageId, and that method returns LastPage.ShownPage when a shown page is set. MeasureCard repeats the shown-page and _openPlace parse in MeasurePageId. review.
- A painted arc is NoteSnapArc, a SnapCandidate of kind Arc. SnapWinner reads Vertex, Edge, and Guideline. review.
- The selected rows are the objects in Selection. LoadStoredPage assigns Sections from the store and leaves Selection on the objects it replaced. review.
- Esc clears the selection in OnToolDisarmKey, which calls GeometrySelectClear. ToolDisarm and GeometryRecordCancel leave Selection. review.

## Packet

- Shared constants. Click slop, vertex square, paper inch, and ortho step have one owner.
- Files: src/Workbench.Editor/Select/SheetView.GeometryVertexDrag.cs, src/Workbench.Editor/Record/SheetView.GeometryFinishLastPoint.cs, src/Workbench.Editor/Paint/SheetView.PaintDraft.cs, src/Workbench.Editor/Paint/SheetView.PaintVertices.cs, src/Workbench.Editor/Record/SheetView.GeometryRecordTyped.cs, src/Workbench.Editor/Scale/SheetView.ScaleCalibrate.cs, src/Workbench.Editor/Ortho/SheetView.Ortho.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
