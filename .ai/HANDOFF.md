Success: Let an existing catalog open after the Form Builder columns were added.
Files: .ai/HANDOFF.md, .ai/STATUS.md, SCHEMA.md, files.json, src/Workbench.Data.Tests/CatalogFormColumns.cs, src/Workbench.Data/AppCatalog.FormColumns.cs, src/Workbench.Data/AppCatalog.Open.cs
Deviation: none
Notes for next session:
- Open adds FormGridWidth and FormGridHeight on ToolTemplate, and OnForm plus the form layout columns on DefaultProperty and ToolBag, when the table exists and the column is missing. Existing rows receive empty text, OnForm 0, and FormOrder 0.
- Preference form-layout keys are not read. A DefaultProperty table that already has rows is not re-seeded.
- GeometryBag has no form columns. An empty DefaultProperty still seeds OnForm 1 for Name, Color, and Takeoff.
