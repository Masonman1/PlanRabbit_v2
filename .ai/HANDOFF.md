Success: Remove the gesture carry. Every draft, selection, and pointer read and write goes through the sheet owners. The window holds only the armed tool.
Files: src/Workbench.Editor/Page/SheetView.GeometryOwners.cs, src/Workbench.Editor/Page/SheetView.GeometryGesture.cs, src/Workbench.Editor/Record/SheetView.GeometryRecordMove.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- GestureCarry is gone. StoreFacts is the only assignment to the three sheet owners.
- Dispatch stores the facts Decide just saw before the effect. _gestureDepth only stops a nested pointer dispatch.
- Finish leaves the tool armed. Escape abandons with no write. Stop is the only End recording. A select writes only that sheet.
