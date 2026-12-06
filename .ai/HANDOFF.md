Success: DecimalPlaces is the default display precision for a property. The evaluator uses it unless the formula contains a Round that overrides it. Copied once to the instance bag and read-only on an instance.
Files: .ai/HANDOFF.md, .ai/STATUS.md, SCHEMA.md, files.json, src/Workbench.Data.Tests/PropertyInvariantChecker.cs, src/Workbench.Data/GeometryStore.EnsureSchema.cs, src/Workbench.Data/GeometryStore.WriteInstance.Bag.cs, src/Workbench.Data/GeometryStore.WriteInstance.Create.cs, src/Workbench.Editor/Properties/FormFields.Number.cs, src/Workbench.Editor/Properties/FormView.xaml.cs, src/Workbench.Editor/Properties/FormulaMath.cs, src/Workbench.Editor/Properties/PropertiesDialog.xaml.cs, src/Workbench.Editor/Properties/PropertyGrid.cs, src/Workbench.Editor/Properties/PropertyResult.cs
Deviation: none
Notes for next session:
- FormulaMath.Format is the only display formatter. NumberField.Present calls it.
- Round(value) uses 0 digits. Round(value, places) uses that count when places is 0 through 15. The outermost Round wins. DecimalPlaces does not change a lookup.
- GeometryBag.DecimalPlaces is copied at create. SaveInstanceRows does not write it. A missing column is added and existing rows receive 0.
