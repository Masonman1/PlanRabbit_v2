Last completed: Thread the job folder through the Job-folder callers and LastPage. Replace reads of the static-backed IsOpen / OpenFolder / JobFile / ReadHeader / PageIds / ReadState / WriteState with calls to the new distinctly-named methods that take a folder. No other surface state changes.
Next allowed: wait for Jim
Files: src/Workbench.Editor/Job/LastPage.cs, src/Workbench.Editor/Job/OpenJob.xaml.cs, src/Workbench.Editor/Job/MoveJob.xaml.cs, src/Workbench.Editor/Job/MoveJob.Checks.cs, src/Workbench.Editor/Job/JobProperties.xaml.cs, src/Workbench.Editor/Job/PageWindow.xaml.cs, src/Workbench.Editor/Job/JobFolder.Ops.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
