Success: Replace the app ingest dispatcher with the simple multi-process model from the harness. Start ProcessorCount - 1 Workbench.Raster.exe children up front, give each a fixed page stride, close stdin after the last page, and let them exit. Keep the New Job dialog, Add Pages, and normal ingest UI. Delete the old WriteParallel complex pool (reuse, cap, look-ahead inbox, ApplyCap). No other change.
Files: src/Workbench.Data/Ingest.LookAhead.cs, src/Workbench.Data/Ingest.WriteParallel.cs, src/Workbench.Data/Ingest.WriteTiff.Walk.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- New Job and Add Pages still open IngestProgress, which calls Ingest.Import. WriteStride starts ProcessorCount - 1 Workbench.Raster.exe children after the page list exists, assigns index % degree, closes stdin, and waits for those processes to exit.
- Reuse, cap, ApplyCap, and the look-ahead inbox are gone. Ingest.LookAhead.cs only reads page extent; files.json still says Producer look-ahead because the files script keeps owns.
- Stage lines that still log are page-stages, producer, producer-prepare, producer-open, insert-pages, wall, worker-start, and dispatch. Blank pages still use Ingest.BlankPage and start no raster process.
