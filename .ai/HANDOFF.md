Success: Fix only the architecture-scan findings in the geometry and draw-layer files: delete unused disarm code, move second concerns onto their owners, and make commit read one instance through the existing store method. No feature work and no behavior change.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Editor/Record/SheetView.DraftSection.cs, src/Workbench.Editor/Record/SheetView.GeometryFinishClick.cs, src/Workbench.Editor/Record/SheetView.GeometryRecordClick.cs, src/Workbench.Editor/Record/SheetView.RecordingState.cs, src/Workbench.Editor/Snap/SheetView.Snap.cs, src/Workbench.Editor/Tool/MainWindow.ArmedTool.cs, src/Workbench.Editor/Tool/MainWindow.PageHasScale.cs, src/Workbench.Editor/Tool/MainWindow.ToolArm.cs, src/Workbench.Editor/Tool/MainWindow.ToolDisarm.cs
Deviation: none
Notes for next session:
- CommitDraftEffect is the only writer of the open draft. It reads the instance with LoadInstance.
- Abandon and End recording are the only callers of DisarmWindowTool. The window holds ArmedToolId.
- Vertex snap hit-testing lives on SheetView.Snap. AddBoxCorners and AddArcEdgeFlags live on SheetView.DraftSection.
