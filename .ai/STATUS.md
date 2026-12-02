Last completed: Introduce an explicit JobSession state machine that owns the open-job lifetime. States are Closed, Opening, Open, Closing. Transitions are Open, Close, and CreateAndOpen. The session is the only code that opens or releases the job connection, sets the open folder, clears or fills overlay caches, or loads the page pane. New Job, Open Job, and startup reopen call the session. No dual path.
Next allowed: wait for Jim
Files: src/Workbench.Editor/Job/JobSession.cs, src/Workbench.Editor/MainWindow.xaml.cs, src/Workbench.Editor/Job/OpenJob.xaml.cs, src/Workbench.Editor/Job/JobFolder.Ops.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
