Success: Correct stale behavioral notes in SCHEMA.md to match the locked model and fully wire GeometryBag.OrderIndex on instance create and load.
Files: SCHEMA.md, src/Workbench.Data/GeometryStore.WriteInstance.cs, src/Workbench.Data/PageStore.Delete.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- A new GeometryBag row copies OrderIndex from the source. ReadInstanceProperties reads OrderIndex and sorts by OrderIndex, then Label. Result on that copy stays empty.
- Developer and Advanced both store OrderIndex as the row index in the planned order.
- Page delete removes PageScale, PageOverlay rows that host or source the page, PageGroupPage, and GeometryInstancePage for that page. An instance with no sections left also loses its GeometryInstancePage rows.