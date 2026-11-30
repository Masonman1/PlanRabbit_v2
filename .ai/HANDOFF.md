Success: Remove the old open-job statics and the dead parameterless wrappers. Open and Release write only the holder. CurrentFolder is the only way to read the open folder.
Files: src/Workbench.Data/JobStore.Open.Core.cs, src/Workbench.Data/PageOverlay.cs, src/Workbench.Data/PageStore.Delete.cs, src/Workbench.Data/PageStore.Level.cs, src/Workbench.Data/PageStore.List.cs, src/Workbench.Data/PageStore.Rename.cs, src/Workbench.Data/PageStore.Rotate.cs, src/Workbench.Data/PageStore.Scale.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- CurrentFolder returns _holder.Folder. _held, _openFolder, OpenFolder, IsOpen, and IsJobOpen are gone.
- Open writes _holder.Connection and _holder.Folder. Release clears those and disposes the connection.
- The 15 parameterless wrappers are gone. Callers use the *For methods. The job was not opened in the app.
