Success: producer look-ahead so the raster inbox stays non-empty
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Data/Ingest.CopyPdf.cs, src/Workbench.Data/Ingest.LookAhead.cs, src/Workbench.Data/Ingest.SplitBookmarks.cs, src/Workbench.Data/Ingest.WriteParallel.cs, src/Workbench.Data/Ingest.WriteTiff.Walk.cs
Deviation: none
Notes for next session:
- LookAheadBound is 8. ExtractAhead blocks in RasterInbox.Add once that many pages are already extracted.
- Page width and height come from MediaBox, CropBox, and Rotate and match PdfPig Page.Width/Height. The content stream is not parsed.
- The pool takes one inbox page only when a worker slot can run it. producer-delay and pool-wait start at that take.
