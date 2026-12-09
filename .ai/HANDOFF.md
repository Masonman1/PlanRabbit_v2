Success: Set UseTiling to false so PDFtoImage no longer tiles pages over 4000 px. The rest of the raster path (200 DPI, 256-color TIFF save, separate-process pool) stays unchanged.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Data/Ingest.PageImage.cs
Deviation: none
Notes for next session:
 - RequestPageImage sets RenderOptions.UseTiling to false on every page. Dpi stays 200.
 - The TileEdge constant is gone. No other file referenced the 4000 px cutoff.
 - Palette TIFF save and the separate-process raster pool were not changed.
