Success: Early-exit detection of mismatched bookmark destinations. On a constant non-zero offset or clear mismatch, switch the whole document to page-identity naming from /PageLabels. Always emit every page. Common safe-bookmark path stays unchanged (zero extra cost). Sequential sheet writes stay.
Files: src/Workbench.Data/Ingest.SplitBookmarks.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- The check samples the first three kept bookmarks in outline order. No /PageLabels, or destination labels that match those bookmarks, keeps bookmark ranges and does not build a label for every page. Two agreeing non-zero offsets, conflicting offsets, or one kept bookmark at a non-zero offset names every page from /PageLabels and stops the outline walk.
- A page with no label is named from the source stem plus _p and a 1-based index padded to three digits. NextSheetPath still suffixes a duplicate sheet PDF. The fed title stays unsuffixed.
- Sheet writes stay one sequential loop. Page label reading stays in Ingest.SplitBookmarks.cs.
