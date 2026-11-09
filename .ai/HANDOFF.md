- A vertex drag stays after Esc. OnVertexDragDown sets _vertexDragActive, and OnToolDisarmKey does not call CancelVertexDrag. review.
- An armed list instance survives Esc, a page change, and Stop. ListArmInstance sets NextFinish, and ToolDisarm leaves it. review.

## Packet

- A selection window does not stay after Esc. OnToolDisarmKey clears the selection window and _selectWindowDown when it clears Selection.
- Files: src/Workbench.Editor/Select/SheetView.GeometrySelectWindow.cs, src/Workbench.Editor/Tool/MainWindow.ToolDisarm.cs, .ai/HANDOFF.md, .ai/STATUS.md, files.csv
- Deviation: none
