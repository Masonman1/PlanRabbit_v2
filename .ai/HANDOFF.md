- A failed geometry load draws an empty page. LoadStoredPage returns false when LoadPage throws, and ShowStoredSections clears Sections. review.
- A failed page read draws as unrotated and unleveled. ReadStoredView swallows RotationOf and LevelOf and stores 0. review.
- A failed scale read returns as if the read finished. ApplyStoredScale swallows the store error, and FeetPerPaperInch returns the cached rate or 0. review.

## Packet

- A failed overlay load or cache fill does not look like success.
- Files: src/Workbench.Editor/Paint/SheetView.Overlay.cs, src/Workbench.Editor/Paint/SheetView.OverlayCache.cs, .ai/HANDOFF.md, .ai/STATUS.md, files.csv
- Deviation: none
