Success: Single owner for pre-geometry schema creation
Files: src/Workbench.Data/JobFolder.Ensure.cs, src/Workbench.Data/GeometryStore.EnsureSchema.cs, src/Workbench.Data/Ingest.WriteTiff.Insert.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- CreatePreGeometry in JobFolder.Ensure.cs owns Page, PageScale, PageOverlay, PageGroup, PageGroupPage, UiState, OpenTab, and OpenTabExpand. JobFolder.Create calls it.
- RequireSchema creates only GeometryInstance, GeometryBag, GeometrySection, GeometryPoint, and GeometryEdgeFlag.
- InsertPages does not call RequireSchema. A new job has those page tables before the first page insert.
