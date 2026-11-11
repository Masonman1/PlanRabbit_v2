## Stored shape

- src/Workbench.Data/GeometryStore.ReadSection.cs, StoredFivePointBox: It matches a five-point rectangle with an empty flag list whose last point repeats the first, and ReadSection then removes that point and sets Closed, so the old stored box is returned as the four-corner shape WriteBox writes.
- src/Workbench.Data/GeometryStore.ReadSection.cs, ReadSection: When the first stored point equals the last, it sets Closed, so a repeated endpoint is presented as the closed flag, including a circle the writer stores with the start repeated and Closed left false.
- src/Workbench.Data/GeometryStore.DeleteSection.cs, SamePoints: It matches a section only when every stored point row equals the section point list, so a box ReadSection has already shortened to four corners does not match the five corners still in the table.

## Packet

- The start/stop circle, tool pick, and list arm call the recording state machine. Green calls Arm and turns red. Red calls Stop, which commits when two or more points are placed, drops the rubberband, disarms, and turns green. Circle color comes from the machine state. Stop and Esc are unchanged. The page does not change.
- Files: src/Workbench.Editor/Record/SheetView.RecordingState.cs, src/Workbench.Editor/MainWindow.PageTree.Instance.cs, src/Workbench.Editor/Tool/MainWindow.ToolPick.cs, src/Workbench.Editor/List/ListArmInstance.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
