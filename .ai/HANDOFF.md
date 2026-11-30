Success: Replace OpenJob.HeldFolder() and JobStore.IsJobOpen(folder) in the Job-folder files with an explicit folder that the caller already has or receives. Do not remove the statics. Do not change SaveProperties.
Files: src/Workbench.Editor/Job/LastPage.cs, src/Workbench.Editor/Job/OpenJob.xaml.cs, src/Workbench.Editor/Job/MoveJob.xaml.cs, src/Workbench.Editor/Job/MoveJob.Checks.cs, src/Workbench.Editor/Job/JobProperties.xaml.cs, src/Workbench.Editor/Job/PageWindow.xaml.cs, src/Workbench.Editor/Job/OverlayPick.xaml.cs, src/Workbench.Editor/Job/JobFolder.Ops.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- Listed Job-folder files pass JobStore.OpenFolder. HeldFolder, IsJobOpen, _held, and _openFolder stay for other callers.
- SaveProperties stays parameterless. JobProperties still calls it.
- OpenJob.IsOpen is JobStore.OpenFolder.Length > 0. Other Editor files still call OpenJob.HeldFolder. The open, move, and properties dialogs were not opened in the running app.
