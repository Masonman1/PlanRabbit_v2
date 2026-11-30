Success: Remove the parameterless JobStore, OpenTab, and PageGroup methods that now have no callers. Keep every folder-taking method. No behavior change.
Files: src/Workbench.Data/JobStore.Open.JobFile.cs, src/Workbench.Data/JobStore.State.cs, src/Workbench.Data/JobStore.Move.cs, src/Workbench.Data/JobStore.SoftDelete.cs, src/Workbench.Data/JobStore.Restore.cs, src/Workbench.Data/OpenTab.cs, src/Workbench.Data/PageGroup.Move.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- Parameterless JobFile, ReadState, WriteState, 3-argument MoveTo, and 2-argument SoftDelete and Restore are gone. JobFileFor and the folder or connection forms remain.
- OpenTab.Read, Replace, and private Open, and PageGroup.Add, Save, MovePage, ClearPage, Delete, List, Pages, and private Open are gone. The For methods remain.
- IsOpen, OpenFolder, _held, _openFolder, and Release stay. Parameterless SaveProperties and PageIds still have callers. Private Headers(string) in Restore.cs and Restore(string) in Move.cs stay.
