Success: In the listed files, stop reading JobStore.OpenFolder. Use JobStore.CurrentFolder instead. Do not remove the statics.
Files: src/Workbench.Editor/Paste/CopyDialog.cs, src/Workbench.Editor/Paste/SheetView.GeometryPasteNew.cs, src/Workbench.Editor/Paste/SheetView.GeometryPasteSame.cs, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, src/Workbench.Editor/Properties/FormDialog.xaml.cs, src/Workbench.Editor/Record/SheetView.RecordingState.cs, src/Workbench.Editor/Scale/SheetView.Scale.cs, src/Workbench.Editor/Select/SheetView.GeometryContext.cs, src/Workbench.Editor/Select/SheetView.GeometryDeleteKey.cs, src/Workbench.Editor/Select/SheetView.GeometryEdgeContext.cs, src/Workbench.Editor/Select/SheetView.GeometryPointEdit.cs, src/Workbench.Editor/Select/SheetView.GeometryPointInsert.cs, src/Workbench.Editor/Select/SheetView.GeometryVertexDrag.cs, src/Workbench.Editor/Tool/MainWindow.ToolArm.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- JobStore.CurrentFolder returns _holder.Folder. OpenFolder, IsOpen, IsJobOpen, _held, and _openFolder remain.
- Listed Paste, Properties, Record, Scale, Select, and Tool files read CurrentFolder and pass it into *For calls and JobGeometryStore.
- PageStore and PageOverlay still read JobStore.OpenFolder. Paste, form dialog, scale, select, and tool arm were not opened.
