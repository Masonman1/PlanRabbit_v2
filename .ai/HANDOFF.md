Success: Delete the unused Definition class. Keep the Definition table requirement and the SCHEMA.md section.
Files: src/Workbench.Domain/Definition.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- Definition.cs is gone. No caller used the class.
- AppCatalog.Open.cs still requires the Definition table columns Key, Kind, and Expression.
- SCHEMA.md ## Definition is unchanged. Kind is linear, area, count, or all.
