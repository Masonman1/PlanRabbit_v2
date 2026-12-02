Success: Make JobSession the only owner of SoftDelete, Restore, Move, and SaveProperties transitions. The four handlers become thin callers. No dual path: the old direct writes to _openFolder and the direct JobStore calls on the holder leave in this packet.
Files: src/Workbench.Editor/Job/JobSession.cs, src/Workbench.Editor/Job/OpenJob.xaml.cs, src/Workbench.Editor/Job/MoveJob.xaml.cs, src/Workbench.Editor/Job/JobProperties.xaml.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- JobSession.SoftDelete, Restore, Move, and SaveProperties are the only callers of those JobStore methods. The four handlers display the returned message and do not write MainWindow._openFolder.
- The open job is released inside the store method so DropPageFiles, Release, and ClearAllPools still run before the folder moves. Session.Close is not called first.
- Delete or restore of the open job leaves the session Closed. Move and SaveProperties reopen the resulting folder. A failure reopens the previous folder or leaves Closed.
