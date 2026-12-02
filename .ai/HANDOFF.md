Success: Introduce an explicit JobSession state machine that owns the open-job lifetime. States are Closed, Opening, Open, Closing. Transitions are Open, Close, and CreateAndOpen. The session is the only code that opens or releases the job connection, sets the open folder, clears or fills overlay caches, or loads the page pane. New Job, Open Job, and startup reopen call the session. No dual path.
Files: src/Workbench.Editor/Job/JobSession.cs, src/Workbench.Editor/MainWindow.xaml.cs, src/Workbench.Editor/Job/OpenJob.xaml.cs, src/Workbench.Editor/Job/JobFolder.Ops.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- JobSession owns the holder and folder. MainWindow.Session is the one instance. _jobHandle and _openFolder are properties over that session so Delete, Move, Restore, and Job Properties still compile.
- Expected open failures return before JobStore.Open releases the held connection. A failure after the connection switches releases the new connection and reopens the previous folder.
- New Job creates the folder before CreateAndOpen. CreateAndOpen does not call JobFolder.Create. If the open fails, it deletes that new folder.
