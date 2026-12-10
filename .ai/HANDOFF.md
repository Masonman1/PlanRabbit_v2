Success: Introduce PropertyStore with Read / Write / Compute and the three-level mapping. No callers yet.
Files: .ai/HANDOFF.md, .ai/STATUS.md, SCHEMA.md, files.json, src/Workbench.Data/PropertyStore.cs
Deviation: none
Notes for next session:
- PropertyStore has no callers. Existing bag writers are unchanged.
- WriteDefinition upserts the PropertyKey row for Key and does not create the table.
- Compute returns the stored Formula. An instance write does not insert a GeometryBag row.
