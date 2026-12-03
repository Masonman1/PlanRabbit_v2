Success: Move Job is enabled when no job is open
Files: src/Workbench.Editor/MainWindow.xaml.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- MoveJobItem.IsEnabled is OpenJob.CanMove() only. Phase Closed still enables Move Job when two or more stores are registered.
- MoveJobClick returns early only when OpenJob.CanMove() is false. It passes Session.Folder, which is empty while Closed.
- MoveJob leaves the source store unset when that folder is empty. Job Properties still requires Phase Open.
