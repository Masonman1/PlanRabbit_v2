Success: Add memory usage logging at key pool points so free RAM and process growth are visible while the pool is filling and running. Remove stage timers that are no longer useful for diagnosis. No other change.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Data/Ingest.RasterChild.cs, src/Workbench.Data/Ingest.TiffEncode.cs, src/Workbench.Data/Ingest.WriteParallel.cs, src/Workbench.Data/Ingest.WriteTiff.Walk.cs
Deviation: none
Notes for next session:
- page-done, pool-assign, and pool-reap log peakWorkingSet and availablePhys through MemoryTiming. Peak is the child PeakWorkingSet64. availablePhys is GlobalMemoryStatusEx AvailablePhys.
- Removed finish-raster, send-page, tiff-io, producer-page, and the standalone result line. Result milliseconds stay inside page-stages.
- The 25-page twentyfive.pdf ingest wrote 25 pages and 25 TIFFs. Remaining stage timers include pack-rows, page-stages, and wall.
