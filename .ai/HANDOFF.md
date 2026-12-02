Success: Session owns the open-job connection; store methods no longer release or reopen the holder
Files: src/Workbench.Editor/Job/JobSession.cs, src/Workbench.Data/JobStore.SoftDelete.cs, src/Workbench.Data/JobStore.Restore.cs, src/Workbench.Data/JobStore.Move.cs, src/Workbench.Data/JobStore.SaveProperties.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- SoftDelete, Restore, MoveTo, and SaveProperties take no OpenJobHolder and no release callback. The private holder Restore is gone.
- CloseConnection drops page files, clears the page pane, and releases the holder before the store call when the target is the open job.
- Delete and restore of the open job leave the session Closed. Move and SaveProperties reopen the resulting folder. A failure while the prior state was Open reopens the previous folder.
