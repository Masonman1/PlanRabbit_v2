Success: Remove the remaining CurrentFolder reads from the Job folder. Constructors and methods receive the open folder from their callers. Do not delete _holder or CurrentFolder.
Files: src/Workbench.Editor/Job/JobProperties.xaml.cs, src/Workbench.Editor/Job/LastPage.cs, src/Workbench.Editor/Job/MoveJob.Checks.cs, src/Workbench.Editor/Job/MoveJob.xaml.cs, src/Workbench.Editor/Job/OpenJob.xaml.cs, src/Workbench.Editor/Job/OverlayPick.xaml.cs, src/Workbench.Editor/Job/PageWindow.xaml.cs, src/Workbench.Editor/MainWindow.xaml.cs, src/Workbench.Editor/MainWindow.Overlay.cs, src/Workbench.Editor/MainWindow.PageTree.Menu.cs, src/Workbench.Editor/MainWindow.PageTree.TabView.cs, src/Workbench.Editor/Page/DeletePage.cs, src/Workbench.Editor/Page/RenamePages.cs, src/Workbench.Editor/Page/RotatePage.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: A failed move of the open job whose folder is still complete does not retry the open when the holder was not restored.
Notes for next session:
- JobProperties, OpenJob, and MoveJob store the folder passed to the constructor. IsOpen and CanMove take that folder.
- LastPage.ShownPage(string?) stays for callers outside this packet and does not read CurrentFolder. The folder overload reads the stored page.
- PageWindow keeps the folder passed to Open. _holder and CurrentFolder stay.
