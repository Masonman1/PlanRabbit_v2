# HANDOFF
Last completed: Drop inserts the row at the insertion point inside its group, the insertion line matches that position, and the new order is written as OrderIndex.
Files: src/Workbench.Editor/Properties/PropertyGrid.cs, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, src/Workbench.Editor/Properties/DeveloperView.xaml.cs, src/Workbench.Data/AppCatalog.Property.cs, src/Workbench.Data/AppCatalog.ToolBag.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- DropAbove draws the 3px line on the top of the hovered row and inserts before that row. DropBelow draws the line on the bottom and inserts after it. A drop stays inside the same group.
- Developer and a default tool write DefaultProperty.OrderIndex. A custom tool writes ToolBag.OrderIndex. The value is that row's index in the grid list.
- An instance drop stays in the grid for the session. GeometryBag has no OrderIndex column.
