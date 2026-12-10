Success: Change the baseline harness so each worker runs in its own process (one process per worker, matching the app’s child-process model). This avoids the PDFtoImage process-wide PDFium lock. Keep the fixed-palette mapping, AntiAliasing = None, uncompressed path, and ProcessorCount - 1 workers. Re-run the Novel PDF and push the new timing log. No other change.
Files: .ai/baseline-timing.log, .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.RasterBaseline/Program.cs
Deviation: none
Notes for next session:
- src/Workbench.RasterBaseline owns the baseline. The project target is net10.0-windows. The package is PDFtoImage 4.1.1.
- Worker count is ProcessorCount - 1. The parent starts one child process per worker of the same exe. Each child opens its own PDF stream and takes pages by stride. Each page is one PDFtoImage render at 200 DPI (AntiAliasing None, UseTiling false, white background, annotations on). SequentialPack maps the flattened pixel onto the fixed 6x6x6 palette and writes one uncompressed strip.
- .ai/baseline-timing.log records the 25-page run at 15 workers. Wall is 10546 ms, dispatch 88 ms, join 9220 ms, pack sum 63827 ms, page-work sum 98246 ms. Page-line peaks are the child process. The total-line peak is the parent. The app ingest path is unchanged.
