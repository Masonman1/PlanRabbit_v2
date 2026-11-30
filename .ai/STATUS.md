Last completed: Introduce a non-static holder for the open job (folder + connection). Open and Release use the holder. The existing statics remain as a temporary bridge so every current caller still compiles. No Editor call site changes in this packet.
Next allowed: wait for Jim
Files: src/Workbench.Data/JobStore.Open.Core.cs, src/Workbench.Data/JobStore.Open.PageIds.cs, src/Workbench.Data/JobStore.Restore.cs, src/Workbench.Data/JobStore.SaveProperties.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
