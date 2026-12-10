Success: Remove nested parallelism from the raster child. Replace the Parallel.For that packs rows in the palette TIFF path with a sequential for loop so each Workbench.Raster.exe packs on a single thread. The parent pool owns concurrency. No other change.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Data/Ingest.TiffEncode.cs
Deviation: none
Notes for next session:
 - SavePaletteTiff packs each row in a sequential for loop. That path has no Parallel.For and no MaxDegreeOfParallelism.
 - The parent pool still owns concurrency. WriteRawPalettes still uses Parallel.ForEach.
 - The 25-page twentyfive.pdf ingest wrote 25 TIFFs whose sizes and SHA-256 hashes matched the parallel pack. Stage timers including pack-rows, page-stages, and wall still logged.
