Success: Replace the hard ParallelWorkerLimit of 4 and the fixed 1.5 GiB budget with a runtime memory-aware worker cap for the raster phase.
Files: src/Workbench.Data/Ingest.WriteParallel.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- ParallelCap reads GlobalMemoryStatusEx AvailablePhys, the same quantity as the Memory "Available Bytes" counter. A failed call reports 0 bytes, so the cap floors at 1. PerformanceCounter is not in the net9.0 shared framework, and the project file is outside this packet.
- The cap subtracts a 3 GiB reserve, divides by the largest page RGBA size (width times height times 4) times 2, then takes the minimum of that and ProcessorCount - 1, floored at 1.
- That cap still limits only the live Workbench.Raster.exe count. Start, finish, cleanup, and error paths are unchanged.
