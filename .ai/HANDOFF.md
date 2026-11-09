- PaintSections paints each stored section and, in that same walk, fills the snap list and chooses the live hover through BeginSnapCandidates, NoteSnapVertex, NoteSnapEdge, NoteSnapBox, and BeginLiveHover in SheetView.PaintSections.cs. review.
- DrawArcEdge paints an arc and notes its snap points from SheetView.PaintSections.cs, and PaintDraft and PaintHover call it. review.
- PaintDraft paints the open draft and commits the snap list through NoteSnapVertex, NoteSnapEdge, NoteSnapBox, and NoteArmedGuidelines in SheetView.PaintDraft.cs. review.
- PaintVertices paints the vertex squares and chooses the hovered vertex through TryHoveredStoredPoint and HoverDistance in SheetView.PaintVertices.cs, and PaintHover calls them. review.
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

- Scan the draw layer for mixed concerns. One file that records and paints, or paints and decides.
- Files: .ai/HANDOFF.md, .ai/STATUS.md, files.csv
- Deviation: none
