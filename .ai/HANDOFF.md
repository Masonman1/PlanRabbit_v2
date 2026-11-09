- An armed list instance survives Esc, a page change, and Stop. ListArmInstance sets NextFinish, and ToolDisarm leaves it. review.

## Packet

- A vertex drag does not stay after Esc. OnToolDisarmKey calls CancelVertexDrag.
- Files: src/Workbench.Editor/Select/SheetView.GeometryVertexDrag.cs, src/Workbench.Editor/Tool/MainWindow.ToolDisarm.cs, .ai/HANDOFF.md, .ai/STATUS.md, files.csv
- Deviation: none
