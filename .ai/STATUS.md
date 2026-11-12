Last completed: ListRowFormat owns only format. Move the MainWindow partial (OnContentRendered, summary chrome handlers, ReloadInstanceLists, and the other summary-lifetime methods) out of ListRowFormat.cs into its own file. Remove any remaining quiet-chrome property sets on the child and summary toggles.
Next allowed: wait for Jim
Files: src/Workbench.Editor/List/ListRowFormat.cs, src/Workbench.Editor/MainWindow.Summary.cs, src/Workbench.Editor/MainWindow.PageTree.OverlaySlot.cs, .ai/HANDOFF.md, .ai/STATUS.md, files.csv
Deviation: none
