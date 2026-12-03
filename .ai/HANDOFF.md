Success: LastPage.SessionIsOpen takes the session instead of reading Application.Current
Files: src/Workbench.Editor/Job/LastPage.cs, src/Workbench.Editor/MainWindow.PageTree.TabView.cs, src/Workbench.Editor/Job/PageWindow.xaml.cs, src/Workbench.Editor/Page/DeletePage.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- LastPage.SessionIsOpen takes the JobSession. It is open only when that session's phase is Open. ShownPage(session, folder, pageId) and Write pass that session.
- The one-argument ShownPage still throws when the id is null. The folder form reads last-page-id only when the page id is null and the passed session is Open. JobSession.Show still reads last-page-id when the job has pages.
- The Developer tab writes DefaultProperty only. Existing ToolBags are not updated.
