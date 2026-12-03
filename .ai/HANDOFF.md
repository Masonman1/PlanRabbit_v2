Success: Migrate all Paint/ call sites from the ViewToPage stub to SheetView.Coordinate.ToPage (and ToView where needed).
Files: src/Workbench.Editor/Paint/SheetView.MeasureCard.cs, src/Workbench.Editor/Paint/SheetView.PaintHover.cs, src/Workbench.Editor/Paint/SheetView.PaintDraft.cs, src/Workbench.Editor/Paint/SheetView.PaintHoverNotes.cs, src/Workbench.Editor/Paint/SheetView.OverlayScale.cs, src/Workbench.Editor/Paint/SheetView.PaintSelectWindow.cs, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- Measure card, hover, draft, hover notes, overlay scale, and select window call ToPage.
- Those call sites are view-to-page only. ToView has no Paint caller.
- ViewToPage, PastePageToView, and LegendPageToView remain stubs for callers outside this packet.
