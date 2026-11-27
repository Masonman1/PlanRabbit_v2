# HANDOFF
Last completed: Advanced grid evaluates Formula live and writes Result for instances
Files: src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, src/Workbench.Data/GeometryStore.WriteInstance.cs, src/Workbench.Data/GeometryStore.EnsureSchema.cs, files.json, .ai/HANDOFF.md, .ai/STATE.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- An instance Formula edit evaluates every formula, including !LinearTotal, !PointCount, and !SegmentCount, and writes GeometryBag.Result. The Result column shows that stored text.
- A tool Formula edit evaluates and shows Result in the grid. Result is not written to DefaultProperty or ToolBag.
- A GeometryBag missing Result is dropped. A new instance copies Result as empty until a Formula edit. The three system primitives are evaluated and are not stored.
