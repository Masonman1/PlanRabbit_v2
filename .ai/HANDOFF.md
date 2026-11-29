Success: Remove the PageWindow._open static. Callers pass the window (or the MainWindow) instead of reading a shared field. No other surface state changes.
Files: src/Workbench.Editor/Job/PageWindow.xaml.cs, src/Workbench.Editor/MainWindow.PageTree.Menu.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- PageWindow.Open takes the MainWindow and the PageWindow to reuse. The static _open field is gone.
- MainWindow stores that window on _pageWindow. OnClosed detaches it and still calls PageBannerClosed.
- The page window was not opened in the running app.
