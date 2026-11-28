# HANDOFF
Last completed: PropertyGrid supports within-group row drag-and-drop with a visible insertion line
Files: src/Workbench.Editor/Properties/PropertyGrid.cs, files.json, .ai/HANDOFF.md, .ai/STATE.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- The new order lives only in the grid item list. Drop does not write GeometryBag, DefaultProperty, ToolBag, or OrderIndex.
- ShowInsertionLine paints the drop line on PART_DragLineIndicator, and only when the target row is in the dragged row's group.
- A drop on another group, a group caption, or another grid is rejected. Reloading the grid restores the stored order.
