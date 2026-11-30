Success: Thread the job folder through the page-level and paint/overlay callers. Replace reads of the static-backed IsOpen / OpenFolder / JobFile and calls that can use the new folder-taking methods with those methods. No Data signature changes. No other surface state changes.
Files: src/Workbench.Editor/Page/DeletePage.cs, src/Workbench.Editor/Page/RenamePages.cs, src/Workbench.Editor/Page/PageFitPan.cs, src/Workbench.Editor/Page/SheetView.PageOpen.cs, src/Workbench.Editor/Paint/SheetView.OverlayCache.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- Delete TIFF path, rename list, fit-pan, JobGeometryStore, and overlay cache keys use FolderOf(OpenJob.HeldFolder()) with IsJobOpen, ListFor, and JobFileFor.
- PageStore.Delete, Rename, Rotate, Level, RotationOf, and LevelOf, and PageOverlay.Listed and Lock, have no folder overload. Those calls and OpenJob.IsOpen stayed. JobStore.IsOpen, OpenFolder, and JobFile stay.
- SheetView.Overlay.cs is not in the tree. PaintSections still calls parameterless JobGeometryStore.
