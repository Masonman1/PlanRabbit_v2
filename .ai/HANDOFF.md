Success: Add the four geometry fact types and the decision-function skeleton. No behavior change.
Files: src/Workbench.Domain/GeometryDecision.cs, src/Workbench.Domain/GeometryDraftFact.cs, src/Workbench.Domain/GeometryPointerFact.cs, src/Workbench.Domain/GeometrySelectionFact.cs, src/Workbench.Domain/GeometryToolFact.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- Decide has no caller. SheetMode, GeometryDraft, and the sheet Selection list are still the live path.
- The armed flag stays on MainWindow.ArmedToolId. GeometryToolFact is the value Decide reads, not a second stored flag.
- CommitDraft is the only draft-write outcome. AbandonDraft and EndRecording are the only disarm outcomes. Decide does not perform those effects.
