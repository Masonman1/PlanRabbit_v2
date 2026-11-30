Success: Make every *For method obtain the open job from the holder (or from an explicit folder/connection argument) and stop calling IsJobOpen. IsJobOpen and the old statics remain for any remaining callers. No Editor file changes.
Files: src/Workbench.Data/OpenTab.cs, src/Workbench.Data/PageGroup.Move.cs, src/Workbench.Data/PageOverlay.cs, src/Workbench.Data/PageStore.Delete.cs, src/Workbench.Data/PageStore.Level.cs, src/Workbench.Data/PageStore.List.cs, src/Workbench.Data/PageStore.Rename.cs, src/Workbench.Data/PageStore.Rotate.cs, src/Workbench.Data/PageStore.Scale.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- *For methods read the folder argument through JobStore.FolderOf. An empty folder is still refused. They do not call IsJobOpen and they do not read the private holder.
- IsJobOpen, OpenFolder, IsOpen, _held, and _openFolder remain. Parameterless wrappers still pass JobStore.OpenFolder.
- No Editor file was changed.
