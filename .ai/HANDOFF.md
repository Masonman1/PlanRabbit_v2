Success: Introduce the geometry fact owners and derive idle, armed, and recording from the tool and the draft. No behavior change.
Files: src/Workbench.Domain/GeometryDraftOwner.cs, src/Workbench.Domain/GeometryPhase.cs, src/Workbench.Domain/GeometryPointerOwner.cs, src/Workbench.Domain/GeometrySelectionOwner.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- Read, the three owners, and Decide have no caller. SheetMode, GeometryDraft, and the sheet Selection list are still the live path.
- ArmedToolId on the window is the only armed flag. GeometryPhaseRead returns Recording, Armed, or Idle and does not store it.
- The owners do not write, arm, or disarm. CommitDraft is the only draft-write outcome. AbandonDraft and EndRecording are the only disarm outcomes.
