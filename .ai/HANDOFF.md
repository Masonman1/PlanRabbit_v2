Success: Move the remaining callers that already have the job folder onto the folder-taking methods added in Packet 2 (and the earlier *For methods). Do not change Data signatures. Do not remove the statics or the parameterless wrappers. Do not change SaveProperties in this packet.
Files: src/Workbench.Editor/Job/PageWindow.xaml.cs, src/Workbench.Editor/Job/OverlayPick.xaml.cs, src/Workbench.Editor/Page/DeletePage.cs, src/Workbench.Editor/Page/RenamePages.cs, src/Workbench.Editor/Page/SheetView.PageTransform.cs, src/Workbench.Editor/Page/SheetView.LevelStore.cs, src/Workbench.Editor/Page/RotatePage.cs, src/Workbench.Editor/Scale/SheetView.Scale.cs, src/Workbench.Editor/MainWindow.PageTree.Face.cs, src/Workbench.Editor/Tool/MainWindow.ToolArm.cs, src/Workbench.Editor/MainWindow.Overlay.cs, src/Workbench.Editor/MainWindow.PageTree.Overlay.cs, src/Workbench.Editor/Paint/SheetView.OverlayScale.cs, src/Workbench.Editor/Paint/SheetView.OverlayCache.cs, src/Workbench.Editor/Paint/SheetView.Overlay.Sync.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- SaveProperties remains the parameterless wrapper. This packet left JobProperties.xaml.cs unchanged.
- Callers pass the folder from OpenJob.HeldFolder. DeletePage opens a read-only connection for ReadHeader and PageIds.
- Parameterless PageStore and PageOverlay wrappers remain.
