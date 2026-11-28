# HANDOFF
Last completed: PropertyGrid supports copy and paste of rows
Files: src/Workbench.Editor/Properties/PropertyGrid.cs, files.json, .ai/HANDOFF.md, .ai/STATE.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- Copied rows stay in the grid item list. Paste does not write GeometryBag, DefaultProperty, or ToolBag.
- Ctrl+C copies the selected rows. Ctrl+V inserts clones immediately after the current row and sets the group columns to that row's group.
- Reloading the grid drops the pasted rows. Ctrl+X copies the rows and does not remove them.
