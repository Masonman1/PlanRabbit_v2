Success: Introduce an explicit mode owner. Modes are Idle, Armed, Recording, VertexDrag, SelectWindow. A single PreviewMouseMove entry point dispatches to the current mode. Transitions only on real events. No behavior change.
Files: src/Workbench.Editor/Page/SheetView.Overlay.cs, src/Workbench.Editor/Page/SheetView.PageStroke.cs, src/Workbench.Editor/Record/SheetView.GeometryRecordMove.cs, src/Workbench.Editor/Select/SheetView.GeometryVertexDrag.cs, src/Workbench.Editor/Select/SheetView.GeometrySelectWindow.cs, src/Workbench.Editor/Record/SheetView.RecordingState.cs, src/Workbench.Editor/Page/SheetView.Mode.cs, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- _mode is the gesture. _vertexDragActive and _selectWindowDown read it. Mouse move does not change it.
- NoteDraftMode runs on left click and Stop. Arm sets Armed. EnterIdle sets Idle unless a vertex drag or select window is active.
- The guide dwell timer, the deferred click, and Escape still call ApplyRecordPointer. That path is not a second mouse-move handler.
