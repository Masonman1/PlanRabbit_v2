Success: Advanced and Developer columns behave as locked
Files: SCHEMA.md, .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Data/AppCatalog.Property.Crud.cs, src/Workbench.Editor/Properties/AdvancedTree.xaml, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, src/Workbench.Editor/Properties/DeveloperView.xaml, src/Workbench.Editor/Properties/DeveloperView.xaml.cs, src/Workbench.Editor/Properties/PropertiesDialog.xaml.cs, src/Workbench.Editor/Properties/PropertyColumns.cs, src/Workbench.Editor/Properties/PropertyGrid.cs
Deviation: none
Notes for next session:
- PropertyColumns owns the unit list, TryEditUnit, CanEdit, lock color, the lit check, and StaysHidden. Both grids call it.
- An Input Units edit stores that same text in Units. Output Units can be stored as a different text afterward. Nothing converts.
- Developer and default-tool locks paint pale blue. A custom tool and an instance of a custom tool paint pale gold. The lightbulb toggle only filters. AdvancedGroup stays hidden.
