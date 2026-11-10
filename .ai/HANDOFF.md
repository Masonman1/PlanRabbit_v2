- ApplyScalePreset stores the page rate and ShowCalibrateLine paints the calibrate segment, both in ScalePresets.cs. review.
- CalibrateLine locks the calibrate end with Ortho and ShowCalibrateLine paints that segment, both in ScalePresets.cs. review.
- Quarter snaps a page rotation to 0, 90, 180, or 270 in SheetView.PageStroke.cs, and PageTransform and LevelPage call it. review.

## Packet

- The level line paint and the angle store are separate.
- Files: src/Workbench.Editor/Page/LevelPage.cs, src/Workbench.Editor/Page/SheetView.LevelStore.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
