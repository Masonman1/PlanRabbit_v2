Success: Thread the job folder through the remaining page-tree partials, Summary, and the listed MainWindow files. Replace reads of the static-backed IsOpen / OpenFolder / JobFile and calls that can use the new folder-taking methods with those methods. No Data signature changes. No other surface state changes.
Files: src/Workbench.Editor/MainWindow.PageTree.Instance.cs, src/Workbench.Editor/MainWindow.PageTree.Instance.Face.cs, src/Workbench.Editor/MainWindow.PageTree.Overlay.cs, src/Workbench.Editor/MainWindow.Summary.cs, src/Workbench.Editor/MainWindow.CustomTools.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- Instance, instance face, summary, and custom tools pass OpenJob.HeldFolder through FolderOf into IsJobOpen, then open project.sqlite from that folder. Overlay ShowParentPage calls JobFileFor.
- PageStore.TryScale, PageOverlay methods, OpenJob.IsOpen, and SaveOpenTabs have no folder overload. Those calls in the listed files stayed.
- JobStore.IsOpen, OpenFolder, and JobFile stay.
