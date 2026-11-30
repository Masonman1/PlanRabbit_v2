Success: Thread the job folder through the remaining Editor callers. Replace reads of the static-backed IsOpen / OpenFolder / JobFile and calls that can use the new folder-taking methods with those methods. No Data signature changes. No other surface state changes.
Files: src/Workbench.Editor/Properties/FormDialog.xaml.cs, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- FormDialog and AdvancedTree OpenStore use FolderOf(OpenJob.HeldFolder()) with IsJobOpen.
- PageStore.Scale and TryScale have no folder overload. Paste, select, recording, tool arm, and page list still call parameterless JobGeometryStore or do not read the job folder. Those calls stayed.
- JobStore.IsOpen, OpenFolder, and JobFile stay.
