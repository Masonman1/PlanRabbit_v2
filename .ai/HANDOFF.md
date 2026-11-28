# HANDOFF
Last completed: PropertyGrid supports cell-level copy and paste
Files: src/Workbench.Editor/Properties/PropertyGrid.cs, files.json, .ai/HANDOFF.md, .ai/STATE.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- Ctrl+C copies the selected cell's mapped text onto the clipboard. It does not clone the row.
- Ctrl+V writes that clipboard text onto the target cell and refreshes the row. It does not insert a row and does not write GeometryBag, DefaultProperty, or ToolBag.
- Ctrl+X copies the cell text and leaves the cell unchanged. Reloading the grid drops the pasted text.
