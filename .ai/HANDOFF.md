Success: In the baseline harness, set AntiAliasing = None on the PDFtoImage RenderOptions and restore the fixed-palette mapping. Keep the parallel (ProcessorCount - 1) uncompressed path. Re-run the Novel PDF and push the new timing log. No other change.
Files: .ai/baseline-timing.log, .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.RasterBaseline/Program.cs, src/Workbench.RasterBaseline/SequentialPack.cs, src/Workbench.RasterBaseline/Workbench.RasterBaseline.csproj
Deviation: none
Notes for next session:
- src/Workbench.RasterBaseline owns the baseline. The project target is net10.0-windows. The package is PDFtoImage 4.1.1.
- Worker count is ProcessorCount - 1. Each worker opens its own PDF stream and takes pages by stride. Each page is one PDFtoImage render at 200 DPI (AntiAliasing None, UseTiling false, white background, annotations on). SequentialPack maps the flattened pixel onto the fixed 6x6x6 palette and writes one uncompressed strip.
- .ai/baseline-timing.log records the 25-page run at 15 workers. Wall is 22343 ms, dispatch 5 ms, join 21946 ms, pack sum 42672 ms, page-work sum 269289 ms. The app ingest path is unchanged.
