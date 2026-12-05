Success: Advanced grid opens an Edit Property dialog for an item row.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, SCHEMA.md, src/Workbench.Data.Tests/CatalogPropertyColumns.cs, src/Workbench.Data/AppCatalog.Scaffold.cs, src/Workbench.Editor/Properties/AdvancedTree.xaml, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, src/Workbench.Editor/Properties/EditPropertyDialog.cs, src/Workbench.Editor/Properties/PropertiesDialog.xaml.cs
Deviation: none
Notes for next session:
- Edit Property Save updates the open Properties draft. SaveTool is the only write, and it now writes DecimalPlaces and Hidden.
- Type is not a grid column. An instance Advanced grid does not open the dialog.
- GeometryBag still does not store Type, DecimalPlaces, or Hidden.
