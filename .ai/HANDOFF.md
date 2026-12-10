Success: Remove the remaining dual-path bag writers and bag-decision sites. PropertyStore is the only owner.
Files: .ai/HANDOFF.md, .ai/STATUS.md, SCHEMA.md, files.json, src/Workbench.Data.Tests/CatalogPropertyColumns.cs, src/Workbench.Data.Tests/PropertyInvariantChecker.cs, src/Workbench.Data/AppCatalog.Property.Crud.cs, src/Workbench.Data/AppCatalog.ToolBag.cs, src/Workbench.Data/GeometryStore.WriteInstance.Bag.cs, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, src/Workbench.Editor/Properties/CellEdit.cs, src/Workbench.Editor/Properties/DeveloperView.xaml.cs, src/Workbench.Editor/Properties/InputView.xaml.cs
Deviation: none
Notes for next session:
- New-instance insert, SaveTool, and copy at create stay.
- Page tree and sheet still use ReadBagValue and WriteInstanceBag.
- PropertyStore is the only writer for definition, template layout, and existing-instance property edits.
