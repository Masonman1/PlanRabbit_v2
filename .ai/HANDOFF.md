Success: In the listed Data files, stop reading JobStore.OpenFolder. The parameterless wrappers use JobStore.CurrentFolder instead. Do not remove the statics.
Files: src/Workbench.Data/PageOverlay.cs, src/Workbench.Data/PageStore.Delete.cs, src/Workbench.Data/PageStore.Level.cs, src/Workbench.Data/PageStore.List.cs, src/Workbench.Data/PageStore.Rename.cs, src/Workbench.Data/PageStore.Rotate.cs, src/Workbench.Data/PageStore.Scale.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- JobStore.CurrentFolder returns _holder.Folder. OpenFolder, IsOpen, IsJobOpen, _held, and _openFolder remain.
- Parameterless PageStore and PageOverlay wrappers pass CurrentFolder into the *For methods. No src file reads JobStore.OpenFolder.
- Page list, delete, level, rename, rotate, scale, and overlay were not opened. Open and Release still assign _holder.Folder and _openFolder together.
