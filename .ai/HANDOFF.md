## Stored shape

- src/Workbench.Data/GeometryStore.ReadSection.cs, StoredFivePointBox: It matches a five-point rectangle with an empty flag list whose last point repeats the first, and ReadSection then removes that point and sets Closed, so the old stored box is returned as the four-corner shape WriteBox writes.
- src/Workbench.Data/GeometryStore.ReadSection.cs, ReadSection: When the first stored point equals the last, it sets Closed, so a repeated endpoint is presented as the closed flag, including a circle the writer stores with the start repeated and Closed left false.
- src/Workbench.Data/GeometryStore.DeleteSection.cs, SamePoints: It matches a section only when every stored point row equals the section point list, so a box ReadSection has already shortened to four corners does not match the five corners still in the table.

## Old columns

- src/Workbench.Data/GeometryStore.EnsureSchema.cs, EnsureClosedColumn: It adds Closed when an existing GeometrySection table lacks that column, while the current CREATE already declares Closed.
- src/Workbench.Data/PageStore.Level.cs, EnsureLevelColumn: It adds LevelDegrees when an existing Page table lacks that column, while InsertPages already creates Page with LevelDegrees.
- src/Workbench.Data/PageStore.Level.cs, LevelOf: It returns 0 when Page has no LevelDegrees column, so an old page reads as unleveled.
- src/Workbench.Data/PageOverlay.cs, EnsureModeColumn: It adds Mode with default Move when an existing PageOverlay table lacks that column, while Ensure already creates the table with Mode.
- src/Workbench.Data/PageOverlay.cs, EnsureAngleColumn: It adds Angle with default 0 when an existing PageOverlay table lacks that column, while Ensure already creates the table with Angle.
- src/Workbench.Data/PageOverlay.cs, EnsureVisibleColumn: It adds Visible with default 1 when an existing PageOverlay table lacks that column, while Ensure already creates the table with Visible.

## Packet

- Paste and circle write the Closed value the reader expects.
- Files: src/Workbench.Editor/Record/SheetView.GeometryRecordCircle.cs, src/Workbench.Editor/Record/SheetView.GeometryFinishClick.cs, src/Workbench.Editor/Paste/SheetView.GeometryPasteGhost.cs, src/Workbench.Editor/Paste/GeometryPaste.Place.cs, src/Workbench.Editor/Select/SheetView.GeometryContext.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
