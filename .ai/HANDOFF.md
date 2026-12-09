Success: Keep every existing ingest-timing log and add stage timers so we can see where time is spent inside the producer, the pool, and the raster worker.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Data/Ingest.BlankPage.cs, src/Workbench.Data/Ingest.RasterChild.cs, src/Workbench.Data/Ingest.TiffEncode.cs, src/Workbench.Data/Ingest.TimingLog.cs, src/Workbench.Data/Ingest.WriteParallel.cs, src/Workbench.Data/Ingest.WriteTiff.Raster.cs, src/Workbench.Data/Ingest.WriteTiff.Walk.cs
Deviation: none
Notes for next session:
- ParallelCap is still ProcessorCount / 2. Existing ingest-timing names are unchanged.
- Child stage lines are written on worker stdout and the parent relays them into the same log. page= is the pool page index.
- quantize, pack-rows, and tiff-io sit inside tiff. page-stages is open-page + raster + bitmap + tiff + result. send-page is the parent slice at the start of page-done.
