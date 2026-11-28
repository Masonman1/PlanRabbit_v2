# HANDOFF
Last completed: A drop is accepted on Developer and on a tool. An instance drop stays refused.
Files: src/Workbench.Editor/Properties/PropertyGrid.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- A same-group drop is Move only after the order is stored and the grid reloads. The in-memory list is not moved.
- An instance drop is None. CommitOrder is null while an instance is open. A drop into a different group is refused.
- Developer and a default tool write DefaultProperty.OrderIndex. A custom tool writes ToolBag.OrderIndex. GeometryBag has no OrderIndex column.
