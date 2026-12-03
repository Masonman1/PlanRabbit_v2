Last completed: Introduce an explicit mode owner. Modes are Idle, Armed, Recording, VertexDrag, SelectWindow. A single PreviewMouseMove entry point dispatches to the current mode. Transitions only on real events. No behavior change.
Next allowed: wait for Jim
Files: src/Workbench.Editor/Page/SheetView.Overlay.cs, src/Workbench.Editor/Page/SheetView.PageStroke.cs, src/Workbench.Editor/Record/SheetView.GeometryRecordMove.cs, src/Workbench.Editor/Select/SheetView.GeometryVertexDrag.cs, src/Workbench.Editor/Select/SheetView.GeometrySelectWindow.cs, src/Workbench.Editor/Record/SheetView.RecordingState.cs, src/Workbench.Editor/Page/SheetView.Mode.cs, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
