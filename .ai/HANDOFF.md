Success: Split ScalePresets.cs so each new file holds one concern. No behavior change.
Files: src/Workbench.Editor/Scale/ScalePresets.cs, src/Workbench.Editor/Scale/ScalePresets.Convert.cs, src/Workbench.Editor/Scale/ScalePresets.Calibrate.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- ScalePresets.cs holds ScalePreset, ScalePresets, and ScaleCaption. ScalePresets.Convert.cs holds ViewToPage, ScalePageId, MainShownTabPageId, and ScalePageIdFromPlace. ScalePresets.Calibrate.cs holds the calibrate session fields, CalibrateLine, ShowCalibrateLine, and ReadCalibrateView. All three are one SheetView partial.
- ReadCalibrateView stays on the calibrate file. ViewToPage, SheetView.ViewScale, and GeometryPasteGhost still call it. SheetView.ScaleCalibrate.cs was not changed.
- Convert owns is View to page. Calibrate owns is Calibrate line. Job is empty on both. ScalePresets.cs owns stays PageScale. concerns is 1 on each.
