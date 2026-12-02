Success: AddPages reads the open job from JobSession.Folder, not LastJobKey
Files: src/Workbench.Editor/Job/AddPages.xaml.cs, src/Workbench.Editor/MainWindow.xaml.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- AddPages.JobReady and the constructor take JobSession and leave the path unused when Phase is not Open.
- The open folder is Session.Folder while Phase is Open.
- RefreshCommands and AddPagesClick pass Session into JobReady, and Add Pages is constructed with that session.
