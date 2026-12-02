Success: Single RequirePage
Files: src/Workbench.Data/PageGroup.Move.cs, src/Workbench.Data/PageStore.Level.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- PageStore.RequirePage in PageStore.Level.cs is the only RequirePage. PageGroup.Move calls PageStore.RequirePage. The other PageStore partials call it on the partial.
- RequirePage is internal static and checks the Page columns.
- Data Class1.cs, Domain Class1.cs, and Editor AssemblyInfo.cs stay untracked and are not in files.json.
