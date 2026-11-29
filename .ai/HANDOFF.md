Success: Split JobStore.Move.cs so each new file holds one concern. No behavior change.
Files: src/Workbench.Data/JobStore.Move.cs, src/Workbench.Data/JobStore.SaveProperties.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- JobStore.Move.cs and JobStore.SaveProperties.cs are one JobStore partial. Private members stay visible across them.
- SaveProperties stays on JobStore.SaveProperties.cs and still calls Relocate, WriteHeaderFile, Restore, and Leaf on JobStore.Move.cs.
- MoveStores, MoveJobs, and MoveTo stay on JobStore.Move.cs. Callers still use new JobStore().SaveProperties and new JobStore().MoveTo.
