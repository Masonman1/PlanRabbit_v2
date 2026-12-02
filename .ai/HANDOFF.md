Success: A new job opens without throwing when GeometryInstancePage does not exist and when a page file is missing. Missing table is treated as empty (per SCHEMA.md). Missing page file is skipped, not thrown from an event handler.
Files: src/Workbench.Data/PageStore.Delete.cs, src/Workbench.Data/GeometryStore.Visibility.cs, src/Workbench.Editor/Page/PageFitPan.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- ReadPageVisible returns an empty list when GeometryInstancePage is absent. Writes still create that table through EnsureInstancePage.
- DeleteFor skips GeometryInstancePage when the table is absent and still removes the page. A present table is still deleted.
- OpenShownPage, called from Loaded and Activated, returns when the page path is empty or the file is not on disk.
