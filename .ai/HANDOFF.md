Success: Temporary ingest timing logs measure the pause after the last page raster and before palette sidecars.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Data/Ingest.BlankPage.cs, src/Workbench.Data/Ingest.Import.cs, src/Workbench.Data/Ingest.TimingLog.cs, src/Workbench.Data/Ingest.WriteParallel.cs, src/Workbench.Data/Ingest.WriteTiff.Insert.cs, src/Workbench.Data/Ingest.WriteTiff.Walk.cs, src/Workbench.Editor/Job/IngestProgress.xaml.cs
Deviation: none
Notes for next session:
- LogIngestTiming is the only timing writer. Lines start with ingest-timing.
- StopRemaining is timed in WriteParallel before it returns. The sidecar gap starts at that return and stops when the palette sidecar phase text is emitted. InsertPages is inside that gap.
- View log appends those lines after the page rows. They are not page rows. A blank page passes a null log, so that InsertPages call is Debug only.
