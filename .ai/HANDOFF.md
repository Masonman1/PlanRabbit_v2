Success: One evaluator. The value of every property is the Result. The bag stores the formula. Result is never stored.
Files: SCHEMA.md, .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Editor/MainWindow.PageTree.Instance.Face.cs, src/Workbench.Editor/MainWindow.Templates.Tree.cs, src/Workbench.Editor/Page/Legend.cs, src/Workbench.Editor/Properties/FormView.xaml.cs, src/Workbench.Editor/Properties/FormulaMath.cs, src/Workbench.Editor/Properties/InputView.xaml, src/Workbench.Editor/Properties/InputView.xaml.cs, src/Workbench.Editor/Properties/PropertiesDialog.xaml.cs, src/Workbench.Editor/Properties/PropertyGrid.cs, src/Workbench.Editor/Properties/PropertyResult.cs, src/Workbench.Editor/Tool/LinearToolList.cs
Deviation: none
Notes for next session:
- FormulaMath.Results is the only place a Result string is produced. Type Text joins. Every other Type uses number math. A Number lookup uses the raw number before conversion. A Text lookup uses the Result.
- GeometryBag has no Type. An instance draft copies Type from the item definition when the dialog loads and does not write it. Lists and titles call PropertyResult.
- The Result column stays. Writes still store empty text there. The computed Result is not stored.
