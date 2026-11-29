Success: Remove the _pageBannerHost static. Callers pass the MainWindow (or banner host) instead of reading a shared field. No other surface state changes.
Files: src/Workbench.Editor/MainWindow.PageBanner.cs, src/Workbench.Editor/Job/PageWindow.xaml.cs, src/Workbench.Editor/MainWindow.Tabs.Paste.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- PageBannerOpened, PageBannerClosed, PageBannerClaim, PageBannerRelinquish, and FollowPaste take the MainWindow. PageWindow passes _host from Open.
- PageBannerLoaded still applies the banner. It no longer stores a host or hooks Closed.
- The page window was not opened in the running app.
