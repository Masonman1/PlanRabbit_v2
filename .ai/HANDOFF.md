- A failed duplicate write returns as if it finished. MainWindow.Duplicate catches WriteInstance and returns. review.
- A missing color load paints every section green. LoadRowBrushes skips LoadJob when the store is missing and swallows LoadJob when it throws, and RowBrush returns Brushes.Green. review.
- A failed overlay load sticks as a bare page. LoadOverlayViews swallows Listed and clears the views, and SyncOverlays returns once _overlaySeenReady is set. review.
- A failed overlay cache fill returns as if it finished. PopulateOverlayCaches swallows Listed and returns, and OpenFolder continues. review.
- A failed geometry load draws an empty page. LoadStoredPage returns false when LoadPage throws, and ShowStoredSections clears Sections. review.
- A failed page read draws as unrotated and unleveled. ReadStoredView swallows RotationOf and LevelOf and stores 0. review.
- A failed scale read returns as if the read finished. ApplyStoredScale swallows the store error, and FeetPerPaperInch returns the cached rate or 0. review.

## Packet

- A failed copy does not consume Ctrl+C.
- Files: src/Workbench.Editor/Paste/CopyDialog.cs, .ai/HANDOFF.md, .ai/STATUS.md, files.csv
- Deviation: none
