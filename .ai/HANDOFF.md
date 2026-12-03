Success: Migrate all Paste/ call sites from the ViewToPage and PastePageToView stubs to SheetView.Coordinate.ToPage and ToView.
Files: src/Workbench.Editor/Paste/SheetView.GeometryPasteClick.cs, src/Workbench.Editor/Paste/SheetView.GeometryPasteGhost.cs, src/Workbench.Editor/Paste/SheetView.GeometryPastePage.cs, src/Workbench.Editor/Paste/CopyDialog.cs, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- Paste click, paste page, copy, and the paste ghost pointer call ToPage.
- Paste ghost points call ToView. PastePageToView is deleted.
- ViewToPage remains for PageFitPan, LevelPage, LegendToggle, and ScaleCalibrate. LegendPageToView remains in Legend.cs.
