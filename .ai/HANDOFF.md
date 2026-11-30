Success: In the listed Job-folder files, stop reading JobStore.OpenFolder. Add a public accessor that returns the folder from the holder, and use that accessor. Do not remove the statics.
Files: src/Workbench.Data/JobStore.Open.Core.cs, src/Workbench.Editor/Job/JobFolder.Ops.cs, src/Workbench.Editor/Job/MoveJob.xaml.cs, src/Workbench.Editor/Job/MoveJob.Checks.cs, src/Workbench.Editor/Job/JobProperties.xaml.cs, src/Workbench.Editor/Job/LastPage.cs, src/Workbench.Editor/Job/OpenJob.xaml.cs, src/Workbench.Editor/Job/OverlayPick.xaml.cs, src/Workbench.Editor/Job/PageWindow.xaml.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- JobStore.CurrentFolder returns _holder.Folder. OpenFolder, IsOpen, IsJobOpen, _held, and _openFolder remain.
- Listed Editor Job files read CurrentFolder and pass that folder into ListFor, RotationOfFor, LevelOfFor, and JobFileFor.
- Callers outside this list still read JobStore.OpenFolder.
