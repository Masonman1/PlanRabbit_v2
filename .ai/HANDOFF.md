Success: Every path after JobFolder.Create that fails or cancels calls FailNewJob
Files: src/Workbench.Editor/Job/NewJob.xaml.cs, src/Workbench.Editor/MainWindow.xaml.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- AcceptClick calls FailNewJob for every folder JobFolder.Create returned, including a PDF job, before the rethrow.
- New Job calls FailNewJob for every IngestOutcome that is not Success. Add Pages does not.
- CreateAndOpen still calls FailNewJob unless the session is Opening or Closing, or the folder is the session folder.
