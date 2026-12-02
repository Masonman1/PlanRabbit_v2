Success: Revert the early-exit / PageLabels naming packet. Restore the pure bookmark Title path for sheet names and ranges. No page-identity sampling, no early-exit, no PageLabels reads.
Files: src/Workbench.Data/Ingest.SplitBookmarks.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- ReadKeptBookmarks returns kept bookmarks only. SplitBookmarks writes one sheet per kept bookmark, from that page through the page before the next, or the last page. Pages before the first kept bookmark are not copied.
- Sheet names are the sanitized bookmark Title. Ingest.SplitBookmarks.cs matches parent 69596cf.
- OffsetSample, IdentitySpans, PageLabels, and NameToken.PageLabels are absent from src.
