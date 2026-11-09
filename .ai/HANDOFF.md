- Paste writes each placed section at the page rate, then reloads the page. GeometryPasteSame and GeometryPasteNew write that loop. review.
- A right-click menu opens at the pointer. GeometryContext and GeometryEdgeContext write that menu. review.
- A new point splits one edge into two flags and keeps the other flags. InsertEditedPoint writes two false flags. InsertArcPoint writes two true flags. review.

## Packet

- Paint constants (dash pair, vertex-square size) live in one place. Callers use them.
- Files: src/Workbench.Editor/Paint/SheetView.PaintConstants.cs, src/Workbench.Editor/Paint/SheetView.PaintSections.cs, src/Workbench.Editor/Paint/SheetView.PaintHover.cs, src/Workbench.Editor/Paint/SheetView.PaintVertices.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
