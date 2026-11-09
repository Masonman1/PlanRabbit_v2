- A finish that does not store still clears the draft and paints the section. GeometryFinishClick leaves kept false when the store is missing or WriteSection throws, then adds the section and clears Draft. review.
- A paste write that throws still drops the armed paste. PasteLoop and GeometryPasteNew catch the store error, and GeometryPasteClick drops _paste after GeometryPasteKey returns. review.
- A paste with no store still drops the armed paste. GeometryPasteSame and GeometryPasteNew return before writing, and GeometryPasteClick drops _paste after GeometryPasteKey returns. review.
- A failed drop of the new row is ignored. SectionDrop catches DeleteSection and returns. review.
- A delete that throws is skipped and the key can still succeed. GeometryDeleteKey continues after DeleteSection, and OnDeleteKey marks the key handled when any section was removed. review.
- A failed copy still consumes Ctrl+C. GeometryCopy returns when the store is missing or LoadJob throws, and OnPasteCopyKey marks the key handled. review.
- A failed duplicate write returns as if it finished. MainWindow.Duplicate catches WriteInstance and returns. review.
- A missing color load paints every section green. LoadRowBrushes skips LoadJob when the store is missing and swallows LoadJob when it throws, and RowBrush returns Brushes.Green. review.
- A failed overlay load sticks as a bare page. LoadOverlayViews swallows Listed and clears the views, and SyncOverlays returns once _overlaySeenReady is set. review.
- A failed overlay cache fill returns as if it finished. PopulateOverlayCaches swallows Listed and returns, and OpenFolder continues. review.
- A failed geometry load draws an empty page. LoadStoredPage returns false when LoadPage throws, and ShowStoredSections clears Sections. review.
- A failed page read draws as unrotated and unleveled. ReadStoredView swallows RotationOf and LevelOf and stores 0. review.
- A failed scale read returns as if the read finished. ApplyStoredScale swallows the store error, and FeetPerPaperInch returns the cached rate or 0. review.

## Packet

- Scan the draw layer for a silent return. A catch that swallows, or an early return that looks like success.
- Files: .ai/HANDOFF.md, .ai/STATUS.md, files.csv
- Deviation: none
