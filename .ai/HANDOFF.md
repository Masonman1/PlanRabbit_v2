Success: Introduce a non-static holder for the open job (folder + connection). Open and Release use the holder. The existing statics remain as a temporary bridge so every current caller still compiles. No Editor call site changes in this packet.
Files: src/Workbench.Data/JobStore.Open.Core.cs, src/Workbench.Data/JobStore.Open.PageIds.cs, src/Workbench.Data/JobStore.Restore.cs, src/Workbench.Data/JobStore.SaveProperties.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- OpenJobHolder stores the open folder and connection. Open writes the holder, then copies it to _held and _openFolder. Release clears both and disposes the connection.
- Parameterless PageIds, ReadHeader, SaveProperties, and Restore Headers read the holder. IsOpen, OpenFolder, and IsJobOpen still read the statics.
- The holder is one shared object because Open and Release run on different JobStore instances. No Editor file was changed.
