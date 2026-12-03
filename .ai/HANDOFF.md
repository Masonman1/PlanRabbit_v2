Success: Cache line width and page scale so the mouse-move and paint path no longer open the catalog or job database for those values. Read once on sheet show and on preference or scale change. No behavior change.
Files: src/Workbench.Editor/Paint/SheetView.PaintSections.cs, src/Workbench.Editor/Paint/SheetView.PaintDraft.cs, src/Workbench.Editor/Paint/SheetView.MeasureCard.cs, src/Workbench.Editor/Page/SheetView.SessionCache.cs, src/Workbench.Editor/Page/SheetView.PageOpen.cs, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- _lineWidth starts at 1. ShowStoredSections and RepaintSections refresh it. PaintSections and PaintDraft read that field. The slider writes the preference, then calls RepaintSections.
- MeasureRate and OpenDraftLength read SessionPageScale from _feetPerPaperInchByPage. ShowStoredSections calls ApplyStoredScale. Scale() assigns that dictionary. FeetPerPaperInch still opens PageStore for callers outside this packet.
- files.json was not refreshed. A page-window sheet does not call ShowStoredSections, so its cache stays at the default until that sheet's RepaintSections or scale write.
