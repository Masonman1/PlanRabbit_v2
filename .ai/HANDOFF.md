Success: One name. The Templates list and the Form name both come from the Name property on the item bag.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, SCHEMA.md, src/Workbench.Data/AppCatalog.ItemName.cs, src/Workbench.Data/AppCatalog.Property.ToolName.cs, src/Workbench.Data/AppCatalog.Scaffold.cs, src/Workbench.Data/AppCatalog.cs, src/Workbench.Editor/MainWindow.Templates.Form.cs, src/Workbench.Editor/Properties/FormView.xaml.cs, src/Workbench.Editor/Properties/PropertiesDialog.xaml.cs
Deviation: none
Notes for next session:
- Item name is the Formula of the bag row labeled Name. ReadItemName reads ToolBag for a custom tool and the first Name row in the default tool's DefaultProperty groups. The Templates list uses that read when the tabs load.
- Properties Save writes that bag row and the grid columns. It does not write ToolTemplate.Name. Cancel returns before the list reload.
- Home Linear still reads ToolTemplate.Name. CopyLinear still sets that column at insert. A new instance still fills an empty Name formula from ReadToolName. Form Builder and cascade are unchanged.
