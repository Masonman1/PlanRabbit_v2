Success: New, Edit, and Delete Property
Files: SCHEMA.md, .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Data.Tests/CatalogPropertyColumns.cs, src/Workbench.Data/AppCatalog.Property.Crud.cs, src/Workbench.Data/AppCatalog.Scaffold.cs, src/Workbench.Editor/Properties/AdvancedTree.xaml, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, src/Workbench.Editor/Properties/DeveloperView.xaml, src/Workbench.Editor/Properties/DeveloperView.xaml.cs, src/Workbench.Editor/Properties/EditPropertyDialog.cs, src/Workbench.Editor/Properties/PropertyRowCommands.cs, src/Workbench.Editor/Properties/PropertiesDialog.xaml.cs
Deviation: none
Notes for next session:
- New Property opens Edit Property empty. Name is required. Group is required only when that surface supplies allowed groups. A custom tool does not.
- Edit and Delete are refused for an instance, a locked row, and a system primitive. On form stays editable. The Lock cell is the unlock.
- Advanced add and delete stay in the draft until Properties Save. SaveTool inserts an empty origin and deletes a missing label for that tool only. Developer inserts or deletes one DefaultProperty row and does not call SaveTool.
