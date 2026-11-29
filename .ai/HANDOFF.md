Success: Split GeometryRecordTyped.cs so each new file holds one concern. No behavior change.
Files: src/Workbench.Editor/Record/SheetView.GeometryRecordTyped.cs, src/Workbench.Editor/Record/SheetView.GeometryRecordTyped.Input.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- SheetView.GeometryRecordTyped.cs holds AddLineDialog, GeometryRecordTyped, OpenAddLine, and the arrow-key hook. SheetView.GeometryRecordTyped.Input.cs holds OnContentChanged and _recordInputHooked. Both are one SheetView partial.
- OnContentChanged still attaches arc, box, typed, finish, last-point, freehand, and record-move. AttachTypedInput stays on the typed-point file.
- Input owns is Recording input. Job is empty. GeometryRecordTyped.cs owns stays GeometryDraft. concerns is 1 on each.
