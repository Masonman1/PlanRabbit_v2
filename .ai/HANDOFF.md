- A selection window stays after Esc. OnSelectWindowDown sets _selectWindowDown, and OnToolDisarmKey clears Selection and leaves the window. review.
- A vertex drag stays after Esc. OnVertexDragDown sets _vertexDragActive, and OnToolDisarmKey does not call CancelVertexDrag. review.
- An armed list instance survives Esc, a page change, and Stop. ListArmInstance sets NextFinish, and ToolDisarm leaves it. review.

## Packet

- Esc while a tool is armed still ends calibrate, level, and overlay scale. OnToolDisarmKey disarms the tool and does not mark Escape handled, so OnCalibrateKey, OnLevelCancelKey, and OnOverlayKey still run.
- Files: src/Workbench.Editor/Tool/MainWindow.ToolDisarm.cs, .ai/HANDOFF.md, .ai/STATUS.md, files.csv
- Deviation: none
