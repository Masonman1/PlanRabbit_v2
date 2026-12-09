Success: Keep the raster-pool instrumentation and change the cap so it is always ProcessorCount / 2. Skip the free-RAM formula for this test.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Data/Ingest.WriteParallel.cs
Deviation: none
Notes for next session:
- ParallelCap returns ProcessorCount / 2 and floors at 1. It does not read free RAM or the largest page. ApplyCap still logs previous, new, largest, freeRam, and processors. freeRam is logged and does not reduce the cap.
- Ingest measurements still go through LogIngestTiming only. The view log still writes those lines into planrabbit-ingest-*.txt.
- The net10.0 / net10.0-windows retarget stays.
