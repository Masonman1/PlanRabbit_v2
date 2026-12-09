Success: Keep the new raster-pool instrumentation and change the cap so it is always ProcessorCount - 1. Skip the free-RAM formula for this test.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Data/Ingest.WriteParallel.cs
Deviation: none
Notes for next session:
- ParallelCap returns ProcessorCount - 1 and floors at 1. It does not read free RAM or the largest page. The 3 GiB reserve and multiplier are gone.
- ApplyCap still logs previous, new, largest, freeRam, and processors. freeRam is logged and does not reduce the cap.
- Ingest measurements still go through LogIngestTiming only. The view log still writes those lines into planrabbit-ingest-*.txt.
