Success: Advanced grid sets property Type on the item definition.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, SCHEMA.md, src/Workbench.Data.Tests/CatalogPropertyColumns.cs, src/Workbench.Data.Tests/PropertyInvariantChecker.cs, src/Workbench.Data/AppCatalog.Property.Crud.cs, src/Workbench.Data/AppCatalog.Property.Seed.cs, src/Workbench.Data/AppCatalog.PropertyColumns.cs, src/Workbench.Data/AppCatalog.Scaffold.cs, src/Workbench.Data/AppCatalog.ToolBag.cs, src/Workbench.Editor/Properties/AdvancedTree.xaml, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, src/Workbench.Editor/Properties/PropertiesDialog.xaml.cs
Deviation: none
Notes for next session:
- Type is a column on DefaultProperty and ToolBag. It is not ValueType. GeometryBag does not store Type, DecimalPlaces, or Hidden.
- Open sets existing rows to Number, and Name to Text, only when the Type column is added. A later open leaves a stored Type.
- The Advanced Type combo is shown for an item. An instance dialog drops it. SaveTool is the only Type write.
