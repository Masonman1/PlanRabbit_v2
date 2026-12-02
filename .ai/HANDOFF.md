Success: Remove unused MainWindow _openFolder setter and _jobHandle property
Files: src/Workbench.Editor/MainWindow.xaml.cs, src/Workbench.Editor/Job/JobSession.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- _openFolder is get-only and returns Session.Folder. OpenJob, MoveJob, and JobProperties keep their own _openFolder fields.
- JobSession.SetFolder is gone. Folder changes stay inside JobSession open and close.
- _jobHandle is gone. The open holder remains JobSession.Handle.
