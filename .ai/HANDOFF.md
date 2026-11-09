- ShowLevelLine paints the level segment and CommitLevel stores the angle, both in LevelPage.cs. review.
- ApplyScalePreset stores the page rate and ShowCalibrateLine paints the calibrate segment, both in ScalePresets.cs. review.
- CalibrateLine locks the calibrate end with Ortho and ShowCalibrateLine paints that segment, both in ScalePresets.cs. review.
- Quarter snaps a page rotation to 0, 90, 180, or 270 in SheetView.PageStroke.cs, and PageTransform and LevelPage call it. review.

## Packet

- The paste ghost paint and the section build are separate.
- Files: src/Workbench.Editor/Paste/SheetView.GeometryPasteGhost.cs, src/Workbench.Editor/Paste/GeometryPaste.Place.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
