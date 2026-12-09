Success: Set the parallel cap to a fixed value of 12 (instead of ProcessorCount / 2). Tiling stays off. All other raster and TIFF behavior stays unchanged.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Data/Ingest.WriteParallel.cs
Deviation: none
Notes for next session:
 - ParallelCap returns 12 and takes no processor count.
 - ApplyCap still sizes once, does not raise the cap while a child is running, and still logs the cap line.
 - UseTiling is still false. The TIFF walk and encoder still use ProcessorCount - 1.
