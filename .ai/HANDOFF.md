Success: Overlap the sequential prefix with raster so the first Workbench.Raster.exe can start as soon as its source PDF (or split sheet) is ready, instead of waiting for the full page list. No dual path.
Files: src/Workbench.Data/Ingest.CopyPdf.cs, src/Workbench.Data/Ingest.SplitBookmarks.cs, src/Workbench.Data/Ingest.WriteTiff.Walk.cs, src/Workbench.Data/Ingest.WriteParallel.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- RasterInbox is the only page intake. Rows grow as each page is accepted. The loop returns after the producer completes and every live child has exited.
- Cap follows the largest RGBA size seen. It is not raised while a child is live, and a larger page does not raise it. A drop stops at the live count.
- One source is split before it is fed. Each sheet is fed as its file is written, and that original plan is not rastered. InsertPages and sidecars still run only after WriteParallel returns.
