Success: In the listed MainWindow files, stop reading JobStore.OpenFolder. Use JobStore.CurrentFolder instead. Do not remove the statics.
Files: src/Workbench.Editor/MainWindow.CustomTools.cs, src/Workbench.Editor/MainWindow.PageTree.Edit.cs, src/Workbench.Editor/MainWindow.PageTree.Face.cs, src/Workbench.Editor/MainWindow.PageTree.Instance.Face.cs, src/Workbench.Editor/MainWindow.PageTree.Instance.cs, src/Workbench.Editor/MainWindow.PageTree.Load.cs, src/Workbench.Editor/MainWindow.PageTree.Menu.cs, src/Workbench.Editor/MainWindow.PageTree.Move.cs, src/Workbench.Editor/MainWindow.PageTree.Open.cs, src/Workbench.Editor/MainWindow.PageTree.Overlay.cs, src/Workbench.Editor/MainWindow.PageTree.TabView.cs, src/Workbench.Editor/MainWindow.Summary.cs, src/Workbench.Editor/MainWindow.Tabs.cs, src/Workbench.Editor/MainWindow.Tabs.Load.cs, src/Workbench.Editor/MainWindow.Tabs.New.cs, src/Workbench.Editor/MainWindow.Overlay.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- JobStore.CurrentFolder returns _holder.Folder. OpenFolder, IsOpen, IsJobOpen, _held, and _openFolder remain.
- Listed MainWindow files that need the open folder read CurrentFolder and pass it into *For calls. MainWindow.PageTree.Expand.cs and MainWindow.xaml.cs had no OpenFolder read.
- Callers outside this list still read JobStore.OpenFolder.
