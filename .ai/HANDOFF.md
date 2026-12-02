Success: Explicit IngestProgress outcome (replace the five flags with one result)
Files: src/Workbench.Editor/Job/IngestProgress.xaml.cs, src/Workbench.Editor/MainWindow.xaml.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- IngestOutcome is Success, Failure with Message, or Cancelled. MainWindow reads it after ShowDialog.
- New Job failure calls FailNewJob and shows the message. Add Pages failure shows the message and does not delete the job.
- Close stays blocked until OK. The constructor no longer takes a delete flag.
