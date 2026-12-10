Success: Move the Form dialog to call only PropertyStore.
Files: .ai/HANDOFF.md, .ai/STATUS.md, SCHEMA.md, files.json, src/Workbench.Data/PropertyStore.cs, src/Workbench.Editor/Properties/FormView.xaml.cs, src/Workbench.Editor/Properties/PropertiesDialog.xaml.cs, src/Workbench.Editor/Properties/PropertyStoreCompute.cs
Deviation: none
Notes for next session:
- PropertyStore.Compute is gone. The form shows PropertyStoreCompute.Compute, which calls FormulaMath.
- Existing-instance accept writes through PropertyStore.WriteInstance and does not call SaveInstanceRows.
- New-instance insert and template SaveTool stay on the existing writers. The form copies an edited Formula onto the shared row for those saves.
