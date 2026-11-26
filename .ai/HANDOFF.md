# HANDOFF
Last completed: Advanced grid loads and writes the full stored columns from the correct bag
Files: src/Workbench.Editor/Properties/AdvancedTree.xaml, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, src/Workbench.Data/AppCatalog.ToolBag.cs, src/Workbench.Data/GeometryStore.WriteInstance.cs, src/Workbench.Data/GeometryStore.EnsureSchema.cs, src/Workbench.Data/PageStore.Delete.cs, .ai/HANDOFF.md, .ai/STATE.md, .ai/STATUS.md, files.json
Deviation: none
Notes for next session:
- Name writes Label, Input Units writes InputUnits, Output Units writes Units, Lock writes Locked, Lightbulb writes Input, and AdvancedGroup writes AdvancedGroup. Result stays read-only.
- A default tool writes DefaultProperty, a custom tool writes ToolBag, and an existing instance writes GeometryBag. !LinearTotal, !PointCount, and !SegmentCount stay read-only.
- A ToolBag missing AdvancedGroup or InputUnits, and a GeometryBag missing the stored columns, are dropped. Old rows are not copied. Instance Name and Color text stays in Formula.
