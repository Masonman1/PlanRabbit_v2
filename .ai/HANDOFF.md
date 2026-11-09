- The live drag point is snapped while the stroke paints, because LiveDragPoint calls SnapWinner in SheetView.GeometryVertexDrag.cs and PaintSections and PaintVertices call DragPoint. review.
- TryStoredBox decides that a section is a box in SheetView.PaintSections.cs, and GeometryVertexDrag calls it. review.
- WriteBox fills the box corners in SheetView.GeometryRecordBox.cs, and PaintSections and GeometryVertexDrag call it. review.
- The open box outline is painted from BoxCorner in SheetView.GeometryRecordBox.cs, which TryOpenBox in SheetView.PaintDraft.cs calls. review.
- The selection window paints the drag rectangle and adds each section that has a point inside it, through PaintSelectWindow and GeometrySelectWindow in SheetView.GeometrySelectWindow.cs. review.
- ShowPasteGhost paints the ghost and GeometryPaste.Place builds the sections PasteLoop stores, both in SheetView.GeometryPasteGhost.cs. review.
- ShowLevelLine paints the level segment and CommitLevel stores the angle, both in LevelPage.cs. review.
- ApplyScalePreset stores the page rate and ShowCalibrateLine paints the calibrate segment, both in ScalePresets.cs. review.
- CalibrateLine locks the calibrate end with Ortho and ShowCalibrateLine paints that segment, both in ScalePresets.cs. review.
- Quarter snaps a page rotation to 0, 90, 180, or 270 in SheetView.PageStroke.cs, and PageTransform and LevelPage call it. review.

## Packet

- Paint methods no longer fill the snap list or choose the live hover.
- Files: src/Workbench.Editor/Paint/SheetView.PaintSections.cs, src/Workbench.Editor/Paint/SheetView.PaintDraft.cs, src/Workbench.Editor/Paint/SheetView.PaintVertices.cs, src/Workbench.Editor/Paint/SheetView.PaintHover.cs, src/Workbench.Editor/Paint/SheetView.PaintSnapNotes.cs, src/Workbench.Editor/Paint/SheetView.PaintHoverNotes.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
