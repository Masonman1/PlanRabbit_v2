Success: In the listed Page and Paint files, stop reading JobStore.OpenFolder. Use JobStore.CurrentFolder instead. Do not remove the statics.
Files: src/Workbench.Editor/Page/DeletePage.cs, src/Workbench.Editor/Page/RenamePages.cs, src/Workbench.Editor/Page/RotatePage.cs, src/Workbench.Editor/Page/PageFitPan.cs, src/Workbench.Editor/Page/SheetView.PageOpen.cs, src/Workbench.Editor/Page/SheetView.LevelStore.cs, src/Workbench.Editor/Page/SheetView.PageTransform.cs, src/Workbench.Editor/Paint/SheetView.OverlayCache.cs, src/Workbench.Editor/Paint/SheetView.Overlay.Sync.cs, src/Workbench.Editor/Paint/SheetView.OverlayScale.cs, src/Workbench.Editor/Paint/SheetView.PaintSections.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- JobStore.CurrentFolder returns _holder.Folder. OpenFolder, IsOpen, IsJobOpen, _held, and _openFolder remain.
- Listed Page and Paint files read CurrentFolder and pass it into *For calls and JobGeometryStore.
- Callers outside this list still read JobStore.OpenFolder. Page delete, rename, rotate, level, and overlay paint were not opened.
