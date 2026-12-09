Success: Add raster-pool instrumentation so a baseline run records wall time, worker lifecycle, and memory at every point that can explain the pool dip.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Data/Ingest.BlankPage.cs, src/Workbench.Data/Ingest.TimingLog.cs, src/Workbench.Data/Ingest.WriteParallel.cs, src/Workbench.Data/Ingest.WriteTiff.Insert.cs, src/Workbench.Data/Ingest.WriteTiff.Walk.cs
Deviation: none
Notes for next session:
- Ingest measurements go through LogIngestTiming only. The view log still writes those lines into planrabbit-ingest-*.txt.
- The cap rule is unchanged: 3 GiB reserve, multiplier 2, the minimum of that quotient and processor count minus 1, and it is not raised while a child is running.
- files.json still owns Ingest.TimingLog.cs as "Temporary ingest timing" because the files script keeps owns on an existing path.
