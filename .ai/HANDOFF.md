Success: Single job-folder open helper
Files: src/Workbench.Data/JobSqlite.cs, src/Workbench.Data/OpenTab.cs, src/Workbench.Data/PageGroup.Move.cs, src/Workbench.Data/PageOverlay.cs, src/Workbench.Data/PageStore.List.cs, src/Workbench.Data/PageStore.Rename.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- JobSqlite.OpenJob is the one read-write open: FolderOf, empty folder throws, incomplete folder throws, then JobSqlite.Open ReadWrite.
- OpenTab.ReadFor returns an empty list when the folder is empty. PageOverlay.ListedFor returns an empty list when the folder is empty or incomplete and does not call OpenJob.
- PageStore.Delete, Level, Rotate, and Scale still open themselves. Data Class1.cs, Domain Class1.cs, and Editor AssemblyInfo.cs stay untracked and are not in files.json.
