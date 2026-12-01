Success: Record whole-process elapsed time from Import start to Finish so the dialog shows total seconds alongside the existing page log.
Files: src/Workbench.Editor/Job/IngestProgress.xaml.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- The stopwatch starts on the first line of Import, before Ingest.Import, and Finish stops it before the complete line is written.
- CompleteText appends invariant one-decimal seconds, for example "job complete - no errors (43.2 s)". The view log uses that same line.
- Page start and end times, exit codes, ShowPhase text, and OK enabling are unchanged.
