Success: Split AppCatalog.Property.cs so each new file holds one concern. No behavior change.
Files: src/Workbench.Data/AppCatalog.Property.cs, src/Workbench.Data/AppCatalog.Property.Crud.cs, src/Workbench.Data/AppCatalog.Property.Seed.cs, src/Workbench.Data/AppCatalog.Property.Groups.cs, src/Workbench.Data/AppCatalog.Property.ToolName.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- AppCatalog.Property.cs is gone. The four files are one AppCatalog partial. Private members stay visible across them.
- EnsureProperty stays on the CRUD partial and calls SeedDefaultProperties when DefaultProperty has no rows. PropertyRecord, PropertyStored, MapProperty, and QueryProperties stay on the CRUD partial.
- KnownGroups and GroupsForType stay on the groups partial. ReadToolName and WriteToolName stay on the tool-name partial.
