- Armed guidelines survive Esc, a page change, and Stop. GeometryGuide adds the origin and leaves _guideDwellTimer running, and ClearGuidelines runs only when snap is off. review.
- A calibrate survives a page change and Stop. BeginCalibrate sets _calibrating, and LoadSheetFrame and DisarmSheet do not call EndCalibrate. review.
- Esc while a tool is armed leaves calibrate, level, and overlay scale running. OnToolDisarmKey marks Escape handled, which stops the route before OnCalibrateKey, and OnLevelCancelKey and OnOverlayKey return on a handled Escape. review.
- A level line survives Stop. BeginLevel sets _leveling, and DisarmSheet does not call CancelLevel. review.
- An overlay scale survives Stop. BeginOverlayScale sets _overlayScaling, and DisarmSheet does not call CancelOverlayScale. review.
- A selection window stays after Esc. OnSelectWindowDown sets _selectWindowDown, and OnToolDisarmKey clears Selection and leaves the window. review.
- A vertex drag stays after Esc. OnVertexDragDown sets _vertexDragActive, and OnToolDisarmKey does not call CancelVertexDrag. review.
- An armed list instance survives Esc, a page change, and Stop. ListArmInstance sets NextFinish, and ToolDisarm leaves it. review.

## Packet

- A page change drops the open recording. LoadSheetFrame calls GeometryRecordCancel before the new page is shown.
- Files: src/Workbench.Editor/MainWindow.Tabs.Load.cs, .ai/HANDOFF.md, .ai/STATUS.md, files.csv
- Deviation: none
