Success: Pre-compute page sizes in the parent process and pass the pixel dimensions to the workers so each worker skips GetPageSize. Keep the multi-process workers, fixed-palette mapping, AntiAliasing = None, and PackBits. Re-run the Novel PDF and push the new timing log. No other change.
Files: .ai/baseline-timing.log, .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.RasterBaseline/Program.cs
Deviation: none
Notes for next session:
- src/Workbench.RasterBaseline owns the baseline. The project target is net10.0-windows. The package is PDFtoImage 4.1.1.
- The parent calls GetPageSize once per page before dispatch and passes each page's pixel width and height as trailing worker arguments. Workers do not call GetPageSize. Worker count is ProcessorCount - 1. Each child opens its own PDF stream and takes pages by stride. Each page is one PDFtoImage render at 200 DPI (AntiAliasing None, UseTiling false, white background, annotations on). SequentialPack maps the flattened pixel onto the fixed 6x6x6 palette and PackBits-encodes each row. PaletteTiff writes compression 32773.
- .ai/baseline-timing.log records the 25-page run at 15 workers. Wall is 10367 ms, dispatch 90 ms, join 9291 ms, pack sum 67461 ms, pure-write sum 129 ms, page-work sum 95848 ms. Page-line peaks are the child process. The total-line peak is the parent. The app ingest path is unchanged.
