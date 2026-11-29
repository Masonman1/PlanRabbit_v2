# HANDOFF
Success: Correct remaining stale behavioral notes in SCHEMA.md and align the highest-risk code paths that contradict the locked model (OrderIndex load/write consistency, last-page-id timing, Preference missing-key behavior, closed-shape notes, Ensure*Column references, page-delete orphans).
Files: SCHEMA.md, src/Workbench.Data/GeometryStore.EnsureSchema.cs, src/Workbench.Data/PageStore.Delete.cs, src/Workbench.Data/AppCatalog.Property.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- A missing GeometryBag or DefaultProperty column fails. Those tables are not dropped. ToolBag is still dropped when AdvancedGroup or InputUnits is missing.
- Page delete removes OpenTab rows for that page and their OpenTabExpand rows. Foreign keys stay off. GeometryBag inserts copy OrderIndex and load sorts by OrderIndex, then Label.
- last-page-id is written only from SaveOpenTabs. LastPage.Show reads it when the job has pages. That id is opened only when no OpenTab rows exist.
