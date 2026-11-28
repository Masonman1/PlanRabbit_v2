# HANDOFF
Last completed: An instance drop writes GeometryBag.OrderIndex and reloads, same as Developer and a tool.
Files: src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, src/Workbench.Data/GeometryStore.WriteInstance.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- An instance drop calls GeometryStore.WriteInstanceOrder. OrderIndex is that row's index in the planned order. Load reads GeometryBag ORDER BY OrderIndex, Label.
- CommitOrder stays StoreOrder while an instance is open. A drop into a different AdvancedGroup stays refused.
- Developer and a default tool still write DefaultProperty.OrderIndex. A custom tool still writes ToolBag.OrderIndex. New bag inserts still omit OrderIndex and store 0.
