Success: Clean files.json owner-column drift. Remove rows for files that no longer exist. Fill every empty owns cell with the concern the file actually owns. Correct every owns cell that names a different concern from the one the file owns. Do not change lines, size, job, concerns, or partial except where a deleted-file row is removed. No code changes.
Files: files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- src/Workbench.Data/Class1.cs, src/Workbench.Domain/Class1.cs, and src/Workbench.Editor/AssemblyInfo.cs still exist, so their rows stayed.
- ListArmInstance.cs owns Next finish. The list-row arm method is gone.
- No inventory row was removed. lines, size, job, concerns, and partial were not changed.
