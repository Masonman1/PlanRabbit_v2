Success: Split MainWindow.PageTree.Select.cs so each new file holds one concern. No behavior change.
Files: src/Workbench.Editor/MainWindow.PageTree.Select.cs, src/Workbench.Editor/MainWindow.PageTree.ClearShown.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- Select.cs holds page-tree selection. ClearShown.cs holds ClearShownPage only. Both are one MainWindow partial.
- ClearShownPage still calls CloseAllSheetTabs(true) then Sheet.DropPageFiles. DeletePage.cs was not edited.
- ClearShown.cs owns is Clear shown page and job is empty. Select.cs owns stays Page tree selection. concerns is 1 on each.
