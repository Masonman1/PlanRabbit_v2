Success: Result converts from Input Units to Output Units
Files: SCHEMA.md, .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, src/Workbench.Editor/Properties/DeveloperView.xaml.cs, src/Workbench.Editor/Properties/FormulaMath.cs, src/Workbench.Editor/Properties/InputView.xaml.cs, src/Workbench.Editor/Properties/PropertiesDialog.xaml.cs, src/Workbench.Editor/Properties/PropertyGrid.cs, src/Workbench.Editor/Properties/UnitConvert.cs
Deviation: none
Notes for next session:
- FormulaMath.Results is the only place a Result string is produced. Lookup uses the formula value before conversion.
- UnitConvert owns ScaleUsable and Apply. Scale Units converts as FT only when every section page on that instance has a positive scale. The feet-per-paper-inch rate is not applied.
- Developer passes an empty job folder, so Scale Units stays unchanged there.
