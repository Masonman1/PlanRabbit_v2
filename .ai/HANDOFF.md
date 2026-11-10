## Stored shape

- src/Workbench.Data/GeometryStore.ReadSection.cs, StoredFivePointBox: It matches a five-point rectangle with an empty flag list whose last point repeats the first, and ReadSection then removes that point and sets Closed, so the old stored box is returned as the four-corner shape WriteBox writes.
- src/Workbench.Data/GeometryStore.ReadSection.cs, ReadSection: When the first stored point equals the last, it sets Closed, so a repeated endpoint is presented as the closed flag, including a circle the writer stores with the start repeated and Closed left false.
- src/Workbench.Data/GeometryStore.DeleteSection.cs, SamePoints: It matches a section only when every stored point row equals the section point list, so a box ReadSection has already shortened to four corners does not match the five corners still in the table.

## Close outside the shared walk

- src/Workbench.Editor/Paste/SheetView.GeometryPasteGhost.cs, ShowPasteGhost: It strokes every stored point as a straight segment and leaves the figure open, so arcs and a Closed return are painted apart from the shared walk.
- src/Workbench.Editor/Paste/SheetView.GeometryPasteGhost.cs, Clone: It copies points and flags and leaves Closed false, so a captured section drops the closed flag the writer stores.
- src/Workbench.Editor/Paste/GeometryPaste.Place.cs, Place: It copies points and flags onto a new section and leaves Closed false, so a placed section is written as the open point list.

## Old columns

- src/Workbench.Data/GeometryStore.EnsureSchema.cs, EnsureClosedColumn: It adds Closed when an existing GeometrySection table lacks that column, while the current CREATE already declares Closed.
- src/Workbench.Data/PageStore.Level.cs, EnsureLevelColumn: It adds LevelDegrees when an existing Page table lacks that column, while InsertPages already creates Page with LevelDegrees.
- src/Workbench.Data/PageStore.Level.cs, LevelOf: It returns 0 when Page has no LevelDegrees column, so an old page reads as unleveled.
- src/Workbench.Data/PageOverlay.cs, EnsureModeColumn: It adds Mode with default Move when an existing PageOverlay table lacks that column, while Ensure already creates the table with Mode.
- src/Workbench.Data/PageOverlay.cs, EnsureAngleColumn: It adds Angle with default 0 when an existing PageOverlay table lacks that column, while Ensure already creates the table with Angle.
- src/Workbench.Data/PageOverlay.cs, EnsureVisibleColumn: It adds Visible with default 1 when an existing PageOverlay table lacks that column, while Ensure already creates the table with Visible.

## Packet

- Editor callers use the shared walk; five-point residuals removed.
- Files: src/Workbench.Editor/Paint/SheetView.PaintSections.cs, src/Workbench.Editor/Paint/SheetView.PaintDraft.cs, src/Workbench.Editor/Paint/SheetView.PaintSnapNotes.cs, src/Workbench.Editor/Paint/SheetView.PaintHoverNotes.cs, src/Workbench.Editor/Select/SheetView.GeometrySelectClick.cs, src/Workbench.Editor/Select/SheetView.GeometryVertexDrag.cs, src/Workbench.Editor/Select/SheetView.GeometryPointInsert.cs, src/Workbench.Editor/Paint/SheetView.MeasureCard.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
