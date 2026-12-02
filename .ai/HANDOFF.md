Success: Remove dead code left by the job-lifetime and pre-geometry cleanups
Files: src/Workbench.Editor/Job/JobSession.cs, src/Workbench.Editor/Job/LastPage.cs, src/Workbench.Editor/Job/OpenJob.xaml.cs, src/Workbench.Editor/MainWindow.Tabs.cs, src/Workbench.Editor/MainWindow.Tabs.New.cs, src/Workbench.Editor/MainWindow.Tabs.Load.cs, src/Workbench.Editor/MainWindow.PageTree.Open.cs, src/Workbench.Editor/MainWindow.PageTree.TabView.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- JobSession.Handle is gone. The private _handle field still holds the open connection.
- Open takes the window and path only. Its five call sites are ReopenLast, CreateAndOpen, Move, SaveProperties, and Open Job.
- LastPage.SetShown is gone. ClearShown(window) only clears the page pane.
