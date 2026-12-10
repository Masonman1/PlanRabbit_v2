Last completed: Remove nested parallelism from the raster child. Replace the Parallel.For that packs rows in the palette TIFF path with a sequential for loop so each Workbench.Raster.exe packs on a single thread. The parent pool owns concurrency. No other change.
Next allowed: Wait for the next approved plan.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Data/Ingest.TiffEncode.cs
Deviation: none
