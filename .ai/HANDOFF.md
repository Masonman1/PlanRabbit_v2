- A draft point from the keyboard is GeometryRecordTyped, a polar offset from the last point. A draft point from a click is SnapWinner. review.
- A stored box is five points and no edge flags. AddBoxCorners writes that shape. TryStretchBox writes it again. TryStoredBox is the test paint and drag use. review.
- The ortho lock is the nearest checked step inside 5 degrees. Ortho projects that lock from the last draft point. CalibrateLine repeats the lock from the calibrate start, and NearestCalibrateAngle repeats NearestAngle. review.
- The page id for a finish and a typed length is ScalePageId, and that method returns LastPage.ShownPage when a shown page is set. MeasureCard repeats the shown-page and _openPlace parse in MeasurePageId. review.
- A painted arc is NoteSnapArc, a SnapCandidate of kind Arc. SnapWinner reads Vertex, Edge, and Guideline. review.

## Packet

- Selection lifetime. LoadStoredPage clears Selection when it replaces Sections. ToolDisarm and GeometryRecordCancel clear Selection the same way OnToolDisarmKey already does.
- Files: src/Workbench.Editor/Page/SheetView.PageOpen.cs, src/Workbench.Editor/Tool/MainWindow.ToolDisarm.cs, src/Workbench.Editor/Record/SheetView.GeometryRecordCancel.cs, src/Workbench.Editor/Select/SheetView.GeometrySelectClear.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
