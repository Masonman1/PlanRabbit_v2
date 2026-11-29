Last completed: Remove the _pageBannerHost static. Callers pass the MainWindow (or banner host) instead of reading a shared field. No other surface state changes.
Next allowed: wait for Jim
Files: src/Workbench.Editor/MainWindow.PageBanner.cs, src/Workbench.Editor/Job/PageWindow.xaml.cs, src/Workbench.Editor/MainWindow.Tabs.Paste.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
