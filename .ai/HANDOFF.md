# HANDOFF
Last completed: Add OrderIndex to GeometryBag.
Files: SCHEMA.md, src/Workbench.Data/GeometryStore.EnsureSchema.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- GeometryBag.OrderIndex is INTEGER NOT NULL DEFAULT 0. A bag missing that column is dropped. No code writes OrderIndex.
- An instance drop stays refused. CommitOrder is null while an instance is open.
- Developer and a default tool write DefaultProperty.OrderIndex. A custom tool writes ToolBag.OrderIndex.
