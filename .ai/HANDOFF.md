Success: Replace the fixed-palette mapping in the baseline harness with the ImageSharp Wu quantizer. Keep the parallel (ProcessorCount - 1) uncompressed path. Re-run the Novel PDF and push the new timing log. No other change.
Files: .ai/baseline-timing.log, .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.RasterBaseline/Program.cs, src/Workbench.RasterBaseline/SequentialPack.cs, src/Workbench.RasterBaseline/Workbench.RasterBaseline.csproj
Deviation: none
Notes for next session:
- src/Workbench.RasterBaseline owns the baseline. The project target is net10.0-windows. Packages are PDFtoImage 4.1.1 and SixLabors.ImageSharp 3.1.12.
- Worker count is ProcessorCount - 1. Each worker opens its own PDF stream and takes pages by stride. Each page is one PDFtoImage render at 200 DPI (UseTiling false, white background, annotations on), then WuQuantizer with Dither null maps the flattened frame onto that page's palette and writes one uncompressed strip.
- .ai/baseline-timing.log records the 25-page run at 15 workers. Wall is 25156 ms, dispatch 6 ms, join 24756 ms, pack sum 70580 ms, page-work sum 299491 ms. The app ingest path still writes PackBits with PaletteQuantizer.
