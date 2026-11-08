- The ortho lock is the nearest checked step inside 5 degrees. Ortho projects that lock from the last draft point. CalibrateLine repeats the lock from the calibrate start, and NearestCalibrateAngle repeats NearestAngle. review.
- The page id for a finish and a typed length is ScalePageId, and that method returns LastPage.ShownPage when a shown page is set. MeasureCard repeats the shown-page and _openPlace parse in MeasurePageId. review.
- A painted arc is NoteSnapArc, a SnapCandidate of kind Arc. SnapWinner reads Vertex, Edge, and Guideline. review.

## Packet

- Typed point through SnapWinner. GeometryRecordTyped computes the polar offset from the last point, then stores SnapWinner of that offset. A typed point and a click store the same way.
- Files: src/Workbench.Editor/Record/SheetView.GeometryRecordTyped.cs, src/Workbench.Editor/Snap/SheetView.SnapWinner.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
