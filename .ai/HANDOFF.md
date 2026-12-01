Success: Keep the PDF open inside each pooled raster process so a page of the same source does not re-open the file.
Files: src/Workbench.Data/Ingest.WriteTiff.Raster.cs, src/Workbench.Data/Ingest.RasterChild.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- ExecuteRaster holds one FileStream for the combined job and source path. WritePage passes that stream to Conversion.ToImage with leaveOpen: true.
- A different source path disposes the previous stream before the next open. A blank line or leaving ExecuteRaster disposes it, and killing the process releases the handle.
- The request line, the pool, the sidecar phase, and the dialog are unchanged.
