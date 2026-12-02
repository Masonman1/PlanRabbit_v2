Success: Single PageScale writer
Files: src/Workbench.Data/Ingest.BlankPage.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- PageStore.ScaleFor is the only insert of a PageScale row. SheetView.Scale already calls it for a later edit.
- Ingest.BlankPage calls ScaleFor after the page row is stored. InsertBlankScale is gone.
- RemoveBlankPage still deletes that page's PageScale row when creation fails after the page insert.
