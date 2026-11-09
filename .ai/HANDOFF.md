- The selection window paints the drag rectangle and adds each section that has a point inside it, through PaintSelectWindow and GeometrySelectWindow in SheetView.GeometrySelectWindow.cs. review.
- ShowPasteGhost paints the ghost and GeometryPaste.Place builds the sections PasteLoop stores, both in SheetView.GeometryPasteGhost.cs. review.
- ShowLevelLine paints the level segment and CommitLevel stores the angle, both in LevelPage.cs. review.
- ApplyScalePreset stores the page rate and ShowCalibrateLine paints the calibrate segment, both in ScalePresets.cs. review.
- CalibrateLine locks the calibrate end with Ortho and ShowCalibrateLine paints that segment, both in ScalePresets.cs. review.
- Quarter snaps a page rotation to 0, 90, 180, or 270 in SheetView.PageStroke.cs, and PageTransform and LevelPage call it. review.

## Packet

- Box helpers live in one owner.
- Files: src/Workbench.Editor/Record/SheetView.GeometryRecordBox.cs, src/Workbench.Editor/Paint/SheetView.PaintSections.cs, src/Workbench.Editor/Paint/SheetView.PaintDraft.cs, src/Workbench.Editor/SheetView.Box.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
