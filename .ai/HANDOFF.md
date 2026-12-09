Success: Clean rewrite of the parallel ingest path on a new branch.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Data/Ingest.CopyPdf.cs, src/Workbench.Data/Ingest.OpenPdf.cs, src/Workbench.Data/Ingest.PageImage.cs, src/Workbench.Data/Ingest.RasterChild.cs, src/Workbench.Data/Ingest.SplitBookmarks.cs, src/Workbench.Data/Ingest.WriteTiff.Raster.cs, src/Workbench.Data/Ingest.WriteTiff.Walk.cs
Deviation: none
Notes for next session:
- OpenPdfDocument is the only PdfDocument.Open. OpenPdfStream is the only raster PDF FileStream, and it reuses the stream for the same path.
- RequestPageImage is the only Conversion.ToImage. The working canvas stays 200 DPI, and tiling still starts at a 4000-pixel edge.
- LookAheadBound stays 8. The pool cap stays ProcessorCount / 2. The child process and the request line are unchanged. WritePageTiff calls SaveTiff.
