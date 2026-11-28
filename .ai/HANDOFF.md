# HANDOFF
Last completed: A drop writes OrderIndex first. The grid then reloads from the stored order. The in-memory list is not the source of truth.
Files: src/Workbench.Editor/Properties/PropertyGrid.cs, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, src/Workbench.Editor/Properties/DeveloperView.xaml.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- A drop writes OrderIndex, then Developer reloads ReadDefaultProperties and a tool reloads ReadToolBag or ReadToolProperties. The grid list is not moved.
- An instance drop does nothing. CommitOrder is cleared while an instance is open. GeometryBag has no OrderIndex column.
- Developer and a default tool write DefaultProperty.OrderIndex. A custom tool writes ToolBag.OrderIndex. The value is that row's index in the planned order. A drop stays inside the same group.
