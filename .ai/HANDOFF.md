Success: Feed each page to the raster inbox as soon as that page’s size is known, instead of waiting for ReadPages to finish the whole plan.
Files: src/Workbench.Data/Ingest.WriteTiff.Walk.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- FeedPlan adds a page to the RasterInbox as soon as that page's point size is read. ReadPages is removed.
- PlanPageCount is the document page count, taken before the page loop, and still drives the page title.
- InsertPages and the sidecar phase run only after WriteParallel returns. The progress text is still "writing palette sidecars".
