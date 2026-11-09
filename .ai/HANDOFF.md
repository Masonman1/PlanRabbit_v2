- Esc while a tool is armed leaves calibrate, level, and overlay scale running. OnToolDisarmKey marks Escape handled, which stops the route before OnCalibrateKey, and OnLevelCancelKey and OnOverlayKey return on a handled Escape. review.
- A selection window stays after Esc. OnSelectWindowDown sets _selectWindowDown, and OnToolDisarmKey clears Selection and leaves the window. review.
- A vertex drag stays after Esc. OnVertexDragDown sets _vertexDragActive, and OnToolDisarmKey does not call CancelVertexDrag. review.
- An armed list instance survives Esc, a page change, and Stop. ListArmInstance sets NextFinish, and ToolDisarm leaves it. review.

## Packet

- Stop ends calibrate, level, and overlay scale. Page change ends calibrate. DisarmSheet calls EndCalibrate, CancelLevel, and CancelOverlayScale. LoadSheetFrame calls EndCalibrate.
- Files: src/Workbench.Editor/Scale/SheetView.ScaleCalibrate.cs, src/Workbench.Editor/MainWindow.Tabs.cs, src/Workbench.Editor/MainWindow.Tabs.Load.cs, .ai/HANDOFF.md, .ai/STATUS.md, files.csv
- Deviation: none
