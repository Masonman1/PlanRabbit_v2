Last completed: Make JobSession the only owner of SoftDelete, Restore, Move, and SaveProperties transitions. The four handlers become thin callers. No dual path: the old direct writes to _openFolder and the direct JobStore calls on the holder leave in this packet.
Next allowed: wait for Jim
Files: src/Workbench.Editor/Job/JobSession.cs, src/Workbench.Editor/Job/OpenJob.xaml.cs, src/Workbench.Editor/Job/MoveJob.xaml.cs, src/Workbench.Editor/Job/JobProperties.xaml.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
