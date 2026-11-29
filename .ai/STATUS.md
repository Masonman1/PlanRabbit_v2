Last completed: Remove the PageWindow._open static. Callers pass the window (or the MainWindow) instead of reading a shared field. No other surface state changes.
Next allowed: wait for Jim
Files: src/Workbench.Editor/Job/PageWindow.xaml.cs, src/Workbench.Editor/MainWindow.PageTree.Menu.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
