## Stored shape

- src/Workbench.Data/GeometryStore.ReadSection.cs, StoredFivePointBox: It matches a five-point rectangle with an empty flag list whose last point repeats the first, and ReadSection then removes that point and sets Closed, so the old stored box is returned as the four-corner shape WriteBox writes.
- src/Workbench.Data/GeometryStore.ReadSection.cs, ReadSection: When the first stored point equals the last, it sets Closed, so a repeated endpoint is presented as the closed flag, including a circle the writer stores with the start repeated and Closed left false.
- src/Workbench.Data/GeometryStore.DeleteSection.cs, SamePoints: It matches a section only when every stored point row equals the section point list, so a box ReadSection has already shortened to four corners does not match the five corners still in the table.

## Packet

- A recording state machine on the sheet owns Idle, Armed, and Recording. Arm sets NextFinish and arms Linear. PlacePoint adds a point, and the second point is Recording. Stop and Esc commit when two or more points are placed, drop the rubberband, and return to Idle. Fewer than two points drop the rubberband and return to Idle with nothing written. Finish and cancel call those transitions.
- Files: src/Workbench.Editor/Record/SheetView.RecordingState.cs, src/Workbench.Editor/Record/SheetView.GeometryFinishClick.cs, src/Workbench.Editor/Record/SheetView.GeometryRecordCancel.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
