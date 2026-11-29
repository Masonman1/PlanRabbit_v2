Success: Split MainWindow.Templates.cs so each new file holds one concern. No behavior change.
Files: src/Workbench.Editor/MainWindow.Templates.cs, src/Workbench.Editor/MainWindow.Templates.Tabs.cs, src/Workbench.Editor/MainWindow.Templates.Tree.cs, src/Workbench.Editor/MainWindow.Templates.Menu.cs, src/Workbench.Editor/MainWindow.Templates.Form.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- MainWindow.Templates.cs is gone. The four files are one MainWindow partial. Private members stay visible across them.
- EditDefaultTool stays on the form partial. AppCatalog stack-walks that method name after SaveToolBag.
- FillTemplateTree stays on the tree partial. DeleteTemplateSlot stays on the menu partial. TemplateCatalogFault and IsDefaultsTab stay on the tabs partial.
