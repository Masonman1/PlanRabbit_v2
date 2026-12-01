Success: Let Delete and Restore run on a job that is not open, without requiring a MainWindow. When the target is the open job, still require the MainWindow handle and refresh the UI. Do not change the open-job fields.
Files: src/Workbench.Data/JobStore.SoftDelete.cs, src/Workbench.Data/JobStore.Restore.cs, src/Workbench.Editor/Job/OpenJob.xaml.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- SoftDelete and Restore take OpenJobHolder?. They throw ArgumentNullException only when the target folder is the open job and the handle is null.
- DeleteClick and RestoreClick require MainWindow only when wasOpen. They pass _jobHandle and the ClearPagePane lambda then, and null otherwise.
- The open-job release lambda still clears _openFolder and calls ClearPagePane. _jobHandle and _openFolder stay.
