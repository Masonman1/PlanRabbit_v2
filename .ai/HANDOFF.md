Success: Make the solution build again after the net10.0 change.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json
Deviation: none
Notes for next session:
- The net10.0 / net10.0-windows retarget stays. A clean bin and obj restore is what made the solution build.
- ParallelCap returns ProcessorCount - 1 and floors at 1. Free RAM and the largest page do not change it. ApplyCap still logs previous, new, largest, freeRam, and processors. freeRam is logged and does not reduce the cap.
- Ingest measurements still go through LogIngestTiming only. The view log still writes those lines into planrabbit-ingest-*.txt.
