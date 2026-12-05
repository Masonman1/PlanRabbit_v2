Success: Templates tab list shows the new name after a custom item Save.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, SCHEMA.md, src/Workbench.Editor/MainWindow.Templates.Form.cs, src/Workbench.Editor/MainWindow.Templates.Tabs.cs
Deviation: none
Notes for next session:
- Custom tool Save reloads the Templates list through ApplyTemplateTabs, which reads ToolTemplate.Name from sqlite. Cancel returns before that reload.
- The in-memory RenameCustomToolRows walk is gone. The right-panel list reloads through ReloadCustomTools after that same Save.
- Home Linear, Form Builder, and the default-tool name patch are unchanged.
