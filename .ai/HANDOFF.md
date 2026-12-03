Success: Snap candidate list is built on page show or stored-geometry change and never rebuilt inside OnRender or on mouse move. The list is the only source for vertex and edge snap. No behavior change.
Files: src/Workbench.Editor/Snap/SheetView.SnapCandidates.cs, src/Workbench.Editor/Page/SheetView.Overlay.cs, src/Workbench.Editor/Page/SheetView.PageOpen.cs, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- RebuildSnapCandidates runs from ShowStoredSections and from CatchStoredPicture when the stored stamp changes. PaintOverlay does not call NotePaintedSections.
- CommitSnapCandidates syncs draft and guideline entries only. A mouse move that does not change them does not rewrite the list, and it does not walk Sections.
- While a vertex drag is past slop, CatchStoredPicture refreshes that one section from the live point. It does not walk the other stored sections.