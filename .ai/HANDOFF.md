- A draft point from the keyboard is GeometryRecordTyped, a polar offset from the last point. A draft point from a click is SnapWinner. review.
- The ortho lock is the nearest checked step inside 5 degrees. Ortho projects that lock from the last draft point. CalibrateLine repeats the lock from the calibrate start, and NearestCalibrateAngle repeats NearestAngle. review.
- The page id for a finish and a typed length is ScalePageId, and that method returns LastPage.ShownPage when a shown page is set. MeasureCard repeats the shown-page and _openPlace parse in MeasurePageId. review.
- A painted arc is NoteSnapArc, a SnapCandidate of kind Arc. SnapWinner reads Vertex, Edge, and Guideline. review.

## Packet

- One box shape. One writer produces the five-point, no-flag box. AddBoxCorners, TryStretchBox, and TryStoredBox use that writer. GeometryGuide expands an open two-corner box through the same method.
- Files: src/Workbench.Editor/Record/SheetView.GeometryFinishClick.cs, src/Workbench.Editor/Record/SheetView.GeometryRecordBox.cs, src/Workbench.Editor/Select/SheetView.GeometryVertexDrag.cs, src/Workbench.Editor/Paint/SheetView.PaintSections.cs, src/Workbench.Editor/Guide/SheetView.GeometryGuide.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
