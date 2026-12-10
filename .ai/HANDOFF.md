Success: Parallelize the baseline harness at ProcessorCount - 1. Keep the fixed-palette uncompressed sequential mapping per page. Add timers for the parallel stages (dispatch, per-page work, and join). Re-run the Novel PDF and push the new timing log. No other change.
Files: .ai/baseline-timing.log, .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.RasterBaseline/Program.cs
Deviation: none
Notes for next session:
- src/Workbench.RasterBaseline owns the baseline. The project target is net10.0-windows and its only package is PDFtoImage 4.1.1.
- Worker count is ProcessorCount - 1. Each worker opens its own PDF stream and takes pages by stride. Each page is still one PDFtoImage render at 200 DPI (UseTiling false, white background, annotations on), the same uniform 6x6x6 palette index, written as one uncompressed strip.
- .ai/baseline-timing.log records the 25-page run at 15 workers. Wall is 22794 ms, dispatch 6 ms, join 22357 ms, page-work sum 264546 ms. The app ingest path still writes PackBits.
