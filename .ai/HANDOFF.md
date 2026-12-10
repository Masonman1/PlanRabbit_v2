Success: Smoke the core geometry gestures and stop a tab or page switch from clearing another sheet’s selection.
Files: src/Workbench.Domain/GeometryDecision.cs, src/Workbench.Editor/Page/SheetView.GeometryGesture.cs, src/Workbench.Editor/Record/SheetView.GeometryRecordCancel.cs, src/Workbench.Editor/MainWindow.Tabs.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- Cancel abandons when the draft is open, the tool is armed, or the draft names an instance.
- Abandon clears the draft and disarms. It does not clear the selection.
- Tab disarm calls AbandonHeldDraft. An idle sheet keeps its selection. LoadStoredPage still clears the sheet whose page was reloaded.
