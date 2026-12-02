Success: “Not open” is expressed with JobSession.Phase, not an empty folder or OpenJob.IsOpen
Files: src/Workbench.Editor/Job/JobSession.cs, src/Workbench.Editor/Job/OpenJob.xaml.cs, src/Workbench.Editor/MainWindow.xaml.cs, src/Workbench.Editor/MainWindow.Overlay.cs, src/Workbench.Editor/Page/DeletePage.cs, src/Workbench.Editor/Page/RenamePages.cs, src/Workbench.Editor/Page/RotatePage.cs, src/Workbench.Editor/Job/JobProperties.xaml.cs, src/Workbench.Editor/Job/LastPage.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- OpenJob.IsOpen is gone. CanMove only checks that two stores exist. New Job and Open Job stay enabled when Phase is Closed.
- Delete, rename, rotate, properties, move, and overlay gates use JobSession.Phase == State.Open.
- LastPage.Write and ShownPage(folder, pageId) read Phase from the main window. The one-argument ShownPage still throws when pageId is null.
