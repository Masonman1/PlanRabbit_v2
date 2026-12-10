Success: Turn PackBits off in the baseline harness. Keep the same fixed-palette sequential mapping, but write an uncompressed strip. Re-run the Novel PDF single-threaded and push the new timing log. No other change.
Files: .ai/baseline-timing.log, .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.RasterBaseline/PaletteTiff.cs, src/Workbench.RasterBaseline/SequentialPack.cs
Deviation: none
Notes for next session:
- src/Workbench.RasterBaseline owns the baseline. The project target is net10.0-windows and its only package is PDFtoImage 4.1.1.
- Each page is one PDFtoImage render at 200 DPI (UseTiling false, white background, annotations on), the same uniform 6x6x6 palette index, written as one uncompressed strip. The TIFF is little-endian, 8-bit, photometric palette, compression 1, resolution 200/1 inch.
- .ai/baseline-timing.log records the 25-page run. Wall is 60307 ms, raster 17437 ms, pack 37884 ms, pure-write 886 ms. Each strip is 50400000 bytes. The app ingest path still writes PackBits.
