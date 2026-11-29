Success: Align SCHEMA.md with remaining dead, missing, and always-empty schema pieces so the file is a reliable source of truth.
Files: SCHEMA.md, src/Workbench.Data/AppCatalog.Open.cs, src/Workbench.Data/AppCatalog.Property.cs, .ai/STATUS.md, .ai/HANDOFF.md, files.json
Deviation: none
Notes for next session:
- Playground is a catalog table created on read or write. An empty table is seeded with three sample rows.
- ItemTemplate and ItemTemplateBag are Future. Open does not require them. Definition is unused and Open still requires it. PropertyCategory and PropertyField have no caller.
- DefaultProperty and ToolBag Unit, InputCondition, and FormPlacement stay empty and unused. Page Dpi, SourcePath, SourcePageIndex, Photometric, WidthInches, and HeightInches are written on insert and not read.
