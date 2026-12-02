Success: Page show and clear go through JobSession; no direct LastPage.Show / ClearShown / LoadPagePane outside the session
Files: src/Workbench.Editor/Job/JobSession.cs, src/Workbench.Editor/Page/DeletePage.cs, src/Workbench.Editor/MainWindow.xaml.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- DeletePage.ShowCurrent calls JobSession.ShowPage(window, keptPageId). AddPagesClick calls JobSession.ShowPage(window).
- ShowPage(window) calls LoadPagePane. ShowPage(window, keptPageId) clears when the session folder is empty, reloads that page when it remains, and otherwise calls Show then ClearShownPage when no page remains.
- LastPage.Show and LastPage.ClearShown are called only from JobSession. LastPage.Show still calls LoadPagePane.
