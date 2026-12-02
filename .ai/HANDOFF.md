Success: Catch exceptions from New Job dialog construction and ShowDialog so a second New shows a message instead of terminating the process.
Files: src/Workbench.Editor/MainWindow.xaml.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- NewJobClick catches exceptions from new NewJob and ShowDialog, shows error.Message titled New Job, and returns. Cancel still returns with no message.
- ShowDialog true still opens the job through the existing blank OpenNewJob path or the IngestProgress path.
- AcceptClick still rethrows after deleting a partial blank folder. NewJobClick displays that exception.
