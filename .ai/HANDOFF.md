Success: Record per-page timings for PDFium render, FlattenOnWhite, quantize, and TIFF write so a run shows where the child time goes.
Files: src/Workbench.Data/Ingest.WriteTiff.Raster.cs, src/Workbench.Data/Ingest.RasterChild.cs, src/Workbench.Data/Ingest.TiffEncode.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- WritePage times Conversion.ToImage and FlattenOnWhite. SavePaletteTiff times BuildPalette plus QuantizeFrame, then the TIFF write through FinishPageTiff.
- The child appends one tab-separated line to pages/timings.txt after the result file is written. A named mutex serializes pool processes. A timings write failure is ignored.
- The request line, the done line, and the result file still carry only the photometric.
