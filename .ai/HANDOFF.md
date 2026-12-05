Success: Developer can use the same Edit Property dialog as Advanced.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Data.Tests/CatalogPropertyColumns.cs, src/Workbench.Data/AppCatalog.Property.Crud.cs, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, src/Workbench.Editor/Properties/DeveloperView.xaml.cs, src/Workbench.Editor/Properties/EditPropertyDialog.cs, src/Workbench.Editor/Properties/PropertiesDialog.xaml.cs
Deviation: none
Notes for next session:
- Edit Property opens on group plus label. An empty label does not open.
- Developer Save writes changed Type, DecimalPlaces, Hidden, Units, and Locked through WriteDefaultProperty, then reads that DefaultProperty row. It does not call SaveTool.
- Advanced still updates the open draft only. An instance Advanced grid does not open the dialog. The two CellEnd paths stay separate.
