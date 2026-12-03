Success: Linear recording (click, move, finish) runs entirely through the explicit mode owner and the overlay. Snap and guidelines plug in. Finish saves one section then disarms. Double-click finish drops a duplicate point within click slop. Esc saves or drops per existing rules. No dual path.
Files: src/Workbench.Editor/Page/SheetView.Mode.cs, src/Workbench.Editor/Record/SheetView.GeometryRecordClick.cs, src/Workbench.Editor/Record/SheetView.GeometryRecordMove.cs, src/Workbench.Editor/Record/SheetView.GeometryFinishLastPoint.cs, src/Workbench.Editor/Record/SheetView.GeometryFinishClick.cs, src/Workbench.Editor/Record/SheetView.RecordingState.cs, src/Workbench.Editor/Snap/SheetView.SnapCandidates.cs, src/Workbench.Editor/Guide/SheetView.GeometryGuide.cs, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- OnModeClick owns linear left click and double-click finish. OnModeMouseMove owns move. Enter calls FinishLinearDraft.
- ApplyRecordPointer updates the overlay only. CommitRecording clears _liveMove so the new section paints on the stored layer.
- DropDuplicateFinishPoint removes the first-half point inside VertexDragSlop. Fewer than two points stays Armed. Esc still calls Stop.
