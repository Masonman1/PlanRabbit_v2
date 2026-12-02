Success: Single owner for failed-new-job folder cleanup
Files: src/Workbench.Editor/Job/JobFolder.Ops.cs, src/Workbench.Editor/Job/NewJob.xaml.cs, src/Workbench.Editor/Job/IngestProgress.xaml.cs, src/Workbench.Editor/Job/JobSession.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- FailNewJob in JobFolder.Ops.cs is the only caller of the private 5-try DeleteNewFolder loop.
- AcceptClick still deletes only a blank-page partial folder, then rethrows so New Job shows the error.
- IngestProgress calls FailNewJob only when deleteNewFolder is true. CreateAndOpen still skips delete while Opening or Closing, and when the folder is the session folder.
